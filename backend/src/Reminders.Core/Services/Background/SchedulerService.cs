using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services.Background;

public sealed class SchedulerService : ISchedulerService
{
    private readonly IReminderRepository reminderRepository;
    private readonly IChannelRepository channelRepository;
    private readonly IDeliveryRepository deliveryRepository;
    private readonly ITransactionalUnitOfWork unitOfWork;

    private readonly TimeProvider timeProvider;
    private readonly int batchSize;

    public SchedulerService(
        IReminderRepository reminderRepository,
        IChannelRepository channelRepository,
        IDeliveryRepository deliveryRepository,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        int batchSize)
    {
        ArgumentNullException.ThrowIfNull(reminderRepository);
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(deliveryRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);

        this.reminderRepository = reminderRepository;
        this.channelRepository = channelRepository;
        this.deliveryRepository = deliveryRepository;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.batchSize = batchSize;
    }

    public async Task ScheduleDueAsync(CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var reminders = await reminderRepository.ListDueForUpdateAsync(
            utcNow, batchSize, cancellationToken);

        if (reminders.Count == 0)
            return;

        var occurrences = reminders.Select(GetCurrentOccurrence).ToArray();
        var keys = occurrences
            .Select(item => (item.Reminder.Id, item.OccurrenceDate))
            .ToArray();

        var completions = await reminderRepository.ListCompletionsAsync(keys, cancellationToken);
        var skippedOccurrences = completions
            .Select(item => (item.ReminderId, item.OccurrenceDate))
            .ToHashSet();

        var deliveries = new List<Delivery>();

        foreach (var (reminder, scheduledAt, occurrenceDate) in occurrences)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!skippedOccurrences.Contains((reminder.Id, occurrenceDate)))
            {
                await AddDeliveriesAsync(reminder, scheduledAt, utcNow, deliveries, cancellationToken);
            }

            var nextNumber = checked(reminder.NextOccurrenceNumber + 1);
            reminder.NextFireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, nextNumber);
            reminder.NextOccurrenceNumber = nextNumber;
        }

        if (deliveries.Count > 0)
            deliveryRepository.AddRange(deliveries);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task AddDeliveriesAsync(
        Reminder reminder,
        DateTime scheduledAt,
        DateTime utcNow,
        List<Delivery> deliveries,
        CancellationToken cancellationToken)
    {
        var targets = await channelRepository.ListTargetsAsync(reminder.TeamId, cancellationToken);

        foreach (var target in targets)
        {
            if (target.CreatedAt > scheduledAt)
                continue;

            deliveries.Add(new Delivery
            {
                Id = Guid.NewGuid(),
                TeamId = reminder.TeamId,
                TargetId = target.Id,
                ReminderId = reminder.Id,
                Title = reminder.Title,
                ScheduledAt = scheduledAt,
                Status = DeliveryStatus.Pending,
                Attempts = 0,
                NextAttemptAt = utcNow,
                CreatedAt = utcNow
            });
        }
    }

    private static (Reminder Reminder, DateTime ScheduledAt, DateOnly OccurrenceDate) GetCurrentOccurrence(Reminder reminder)
    {
        var scheduledAt = reminder.NextFireAt
            ?? throw new InvalidOperationException(
                $"У наступившего напоминания {reminder.Id} отсутствует NextFireAt."
            );

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(reminder.TimeZoneId);
        var localTime = TimeZoneInfo.ConvertTimeFromUtc(scheduledAt, timeZone);

        return (reminder, scheduledAt, DateOnly.FromDateTime(localTime));
    }
}
