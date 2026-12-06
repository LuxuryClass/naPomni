using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class DeliveryService
{
    private readonly IDeliveryRepository deliveryRepository;
    private readonly IChannelRepository channelRepository;
    private readonly TeamAccess teamAccess;
    private readonly TimeProvider timeProvider;

    public DeliveryService(
        IDeliveryRepository deliveryRepository,
        IChannelRepository channelRepository,
        TeamAccess teamAccess,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(deliveryRepository);
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(teamAccess);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.deliveryRepository = deliveryRepository;
        this.channelRepository = channelRepository;
        this.teamAccess = teamAccess;
        this.timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<DeliveryResponse>> ListHistoryAsync(Guid userId, Guid teamId, int limit, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        if (limit <= 0)
            throw new ValidationException("Количество отправок в истории должно быть больше нуля.");

        var fromUtc = timeProvider.GetUtcNow().UtcDateTime.AddMonths(-1);
        var deliveries = await deliveryRepository.ListHistoryAsync(teamId, fromUtc, limit, cancellationToken);
        if (deliveries.Count == 0)
            return [];

        var channels = await channelRepository.ListTargetsAsync(teamId, cancellationToken);
        var channelTitles = channels.ToDictionary(channel => channel.Id, channel => channel.Title);

        return deliveries.Select(delivery => new DeliveryResponse
        {
            DeliveryId = delivery.Id,
            TeamId = delivery.TeamId,
            ReminderId = delivery.ReminderId,
            ChannelTargetId = delivery.TargetId,
            ChannelTitle = channelTitles.GetValueOrDefault(delivery.TargetId),
            Title = delivery.Title,
            ScheduledAt = delivery.ScheduledAt,
            DeliveredAt = delivery.DeliveredAt,
            Status = delivery.Status,
            Attempts = delivery.Attempts,
            LastError = delivery.LastError
        }).ToArray();
    }

    public async Task RetryAsync(Guid userId, Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var delivery = await deliveryRepository.FindByIdAsync(teamId, deliveryId, cancellationToken)
            ?? throw new NotFoundException("Отправка не найдена.");

        if (delivery.Status != DeliveryStatus.Failed)
        {
            throw new ConflictException(
                ErrorCodes.DeliveryRetryConflict, "Повторить можно только неудачную отправку.");
        }

        var queued = await deliveryRepository.TryRequeueFailedAsync(
            teamId, deliveryId, delivery.Attempts, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        if (!queued)
        {
            throw new ConflictException(
                ErrorCodes.DeliveryRetryConflict, "Состояние отправки изменилось. Обновите историю отправок.");
        }
    }
}
