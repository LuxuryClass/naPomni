using Microsoft.Extensions.Logging;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services.Background;

public sealed class DispatcherService
{
    private readonly IDeliveryRepository deliveryRepository;
    private readonly IChannelRepository channelRepository;
    private readonly IReminderRepository reminderRepository;
    private readonly ChannelRegistry channelRegistry;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<DispatcherService> logger;
    private readonly TimeSpan leaseDuration;
    private readonly TimeSpan sendTimeout;
    private readonly Uri appBaseUri;

    public DispatcherService(
        IDeliveryRepository deliveryRepository,
        IChannelRepository channelRepository,
        IReminderRepository reminderRepository,
        ChannelRegistry channelRegistry,
        TimeProvider timeProvider,
        ILogger<DispatcherService> logger,
        TimeSpan leaseDuration,
        TimeSpan sendTimeout,
        Uri appBaseUri)
    {
        ArgumentNullException.ThrowIfNull(deliveryRepository);
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(reminderRepository);
        ArgumentNullException.ThrowIfNull(channelRegistry);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(appBaseUri);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(sendTimeout, TimeSpan.Zero);

        if (!appBaseUri.IsAbsoluteUri ||
           (appBaseUri.Scheme != Uri.UriSchemeHttp && appBaseUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException(
                "Адрес приложения должен быть абсолютным HTTP- или HTTPS-адресом.",
                nameof(appBaseUri)
            );
        }

        this.deliveryRepository = deliveryRepository;
        this.channelRepository = channelRepository;
        this.reminderRepository = reminderRepository;
        this.channelRegistry = channelRegistry;
        this.timeProvider = timeProvider;
        this.logger = logger;
        this.leaseDuration = leaseDuration;
        this.sendTimeout = sendTimeout;
        this.appBaseUri = appBaseUri;
    }

    public Task<IReadOnlyList<Delivery>> ClaimDueAsync(int limit, CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        return deliveryRepository.ClaimDueAsync(
            utcNow,
            utcNow.Add(leaseDuration),
            limit,
            cancellationToken
        );
    }

    public async Task DispatchAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        cancellationToken.ThrowIfCancellationRequested();

        if (delivery.Status != DeliveryStatus.Sending ||
            delivery.LeaseToken is not Guid leaseToken ||
            delivery.LockedUntil is not DateTime lockedUntil ||
            delivery.Attempts <= 0)
        {
            throw new ArgumentException(
                "Для отправки нужна захваченная доставка с токеном и сроком захвата.",
                nameof(delivery)
            );
        }

        if (lockedUntil <= timeProvider.GetUtcNow().UtcDateTime)
            return;

        var target = await channelRepository.FindTargetAsync(
            delivery.TeamId, delivery.TargetId, cancellationToken);

        var remainingLease = lockedUntil - timeProvider.GetUtcNow().UtcDateTime;
        if (remainingLease <= TimeSpan.Zero)
            return;

        SendResult result;
        if (target is null)
        {
            result = SendResult.PermanentFailure("Чат доставки не найден.");
        }
        else if (channelRegistry.FindSender(target.Type) is not { } sender)
        {
            result = SendResult.PermanentFailure($"Для канала {target.Type} не зарегистрирован отправитель.");
        }
        else
        {
            var message = await CreateMessageAsync(delivery, cancellationToken);
            remainingLease = lockedUntil - timeProvider.GetUtcNow().UtcDateTime;
            if (remainingLease <= TimeSpan.Zero)
                return;

            result = await SendAsync(sender, target.Address, message, remainingLease, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var saved = await SaveResultAsync(delivery, leaseToken, result, cancellationToken);
        if (!saved && logger.IsEnabled(LogLevel.Debug))
        {
            logger.LogDebug(
                "Захват доставки {DeliveryId} больше не действует. Результат пропущен.",
                delivery.Id);
        }
    }

    private async Task<ChannelMessage> CreateMessageAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        var scheduledAt = new DateTimeOffset(delivery.ScheduledAt, TimeSpan.Zero);
        var reminder = delivery.ReminderId is Guid reminderId
            ? await reminderRepository.FindByIdAsync(delivery.TeamId, reminderId, cancellationToken)
            : null;
        var remindersUri = reminder is not null
            ? new Uri(appBaseUri, $"/teams/{delivery.TeamId:D}/reminders")
            : null;

        if (reminder?.TimeZoneId is string timeZoneId
            && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId, out var timeZone))
        {
            var localTime = TimeZoneInfo.ConvertTime(scheduledAt, timeZone);
            return new ChannelMessage(delivery.Title, localTime, remindersUri);
        }

        return new ChannelMessage(delivery.Title, scheduledAt, remindersUri, isFallbackTime: true);
    }

    private async Task<SendResult> SendAsync(
        IChannelSender sender,
        string address,
        ChannelMessage message,
        TimeSpan remainingLease,
        CancellationToken cancellationToken)
    {
        var timeout = remainingLease < sendTimeout ? remainingLease : sendTimeout;

        using var deadline = new CancellationTokenSource(timeout, timeProvider);
        using var attemptCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken, deadline.Token);

        try
        {
            return await sender.SendAsync(address, message, attemptCancellation.Token);
        }
        catch (Exception exception) when (
            !cancellationToken.IsCancellationRequested &&
            (exception is OperationCanceledException or TimeoutException or HttpRequestException))
        {
            return SendResult.TransientFailure("Не удалось получить ответ от сервиса доставки.");
        }
    }

    private Task<bool> SaveResultAsync(
        Delivery delivery,
        Guid leaseToken,
        SendResult result,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var error = result.ErrorMessage ?? "Не удалось отправить сообщение.";

        return result.Status switch
        {
            SendStatus.Succeeded => deliveryRepository.TryMarkDeliveredAsync(
                delivery.Id, leaseToken, utcNow, cancellationToken),

            SendStatus.TransientFailure => deliveryRepository.TryScheduleRetryAsync(
                delivery.Id,
                leaseToken,
                utcNow.Add(RetryPolicy.GetDelay(delivery.Attempts, result.RetryAfter)),
                error,
                cancellationToken),

            SendStatus.PermanentFailure when result.MarkTargetBroken =>
                deliveryRepository.TryMarkFailedAndSetBrokenReasonAsync(
                    delivery.Id, leaseToken, error, cancellationToken),

            SendStatus.PermanentFailure => deliveryRepository.TryMarkFailedAsync(
                delivery.Id, leaseToken, error, cancellationToken),

            _ => throw new InvalidOperationException(
                $"Неизвестный результат отправки: {result.Status}."
            )
        };
    }
}
