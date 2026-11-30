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
    private readonly IUnitOfWork unitOfWork;

    private readonly TimeProvider timeProvider;
    private readonly int batchSize;

    public SchedulerService(
        IReminderRepository reminderRepository,
        IChannelRepository channelRepository,
        IDeliveryRepository deliveryRepository,
        IUnitOfWork unitOfWork,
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
        var reminders = await reminderRepository
            .ListDueAsync(utcNow, batchSize, cancellationToken);

        if (reminders.Count == 0)
            return;

        var deliveries = new List<Delivery>();

        foreach (var reminder in reminders)
        {
            var scheduledAt = reminder.NextFireAt
                ?? throw new InvalidOperationException(
                    $"У наступившего напоминания {reminder.Id} отсутствует NextFireAt."
                );

            var nextOccurrenceNumber = checked(reminder.NextOccurrenceNumber + 1);
            var nextFireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, nextOccurrenceNumber);
            var targets = await channelRepository.ListTargetsAsync(reminder.TeamId, cancellationToken);

            foreach (var target in targets)
            {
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
                    CreatedAt = utcNow,
                });
            }

            reminder.NextOccurrenceNumber = nextOccurrenceNumber;
            reminder.NextFireAt = nextFireAt;
        }

        if (deliveries.Count > 0)
            deliveryRepository.AddRange(deliveries);

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
