using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;

namespace Reminders.Core.Tests.Services;

public class SchedulerServiceTests
{
    private const int BatchSize = 10;
    private static readonly DateTime UtcNow = new(2025, 1, 15, 10, 5, 0, DateTimeKind.Utc);

    private readonly IReminderRepository reminderRepository = Substitute.For<IReminderRepository>();
    private readonly IChannelRepository channelRepository = Substitute.For<IChannelRepository>();
    private readonly IDeliveryRepository deliveryRepository = Substitute.For<IDeliveryRepository>();
    private readonly IUnitOfWork unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly SchedulerService scheduler;

    public SchedulerServiceTests()
    {
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(UtcNow));
        scheduler = new SchedulerService(
            reminderRepository,
            channelRepository,
            deliveryRepository,
            unitOfWork,
            timeProvider,
            BatchSize
        );
    }

    [Fact]
    public async Task StagesAllDeliveriesAndSavesUpdatedSchedulesOnce()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var dailyScheduledAt = UtcNow.AddMinutes(-5);
        var oneTimeScheduledAt = UtcNow.AddMinutes(-2);
        var dailyReminder = CreateReminder("Ежедневное напоминание", dailyScheduledAt, RepeatUnit.Day);
        var oneTimeReminder = CreateReminder("Разовое напоминание", oneTimeScheduledAt);

        var firstTarget = CreateTarget(dailyReminder.TeamId);
        var secondTarget = CreateTarget(dailyReminder.TeamId);
        var thirdTarget = CreateTarget(oneTimeReminder.TeamId);

        reminderRepository.ListDueAsync(UtcNow, BatchSize, cancellationToken)
            .Returns(new[] { dailyReminder, oneTimeReminder });
        channelRepository.ListTargetsAsync(dailyReminder.TeamId, cancellationToken)
            .Returns(new[] { firstTarget, secondTarget });
        channelRepository.ListTargetsAsync(oneTimeReminder.TeamId, cancellationToken)
            .Returns(new[] { thirdTarget });

        Delivery[] stagedDeliveries = [];
        deliveryRepository
            .When(repository => repository.AddRange(Arg.Any<IEnumerable<Delivery>>()))
            .Do(call => stagedDeliveries = call.Arg<IEnumerable<Delivery>>().ToArray());

        unitOfWork.SaveChangesAsync(cancellationToken).Returns(_ =>
        {
            Assert.Equal(1, dailyReminder.NextOccurrenceNumber);
            Assert.Equal(dailyScheduledAt.AddDays(1), dailyReminder.NextFireAt);
            Assert.Equal(1, oneTimeReminder.NextOccurrenceNumber);
            Assert.Null(oneTimeReminder.NextFireAt);

            Assert.Equal(
                new[] { firstTarget.Id, secondTarget.Id, thirdTarget.Id }.Order(),
                stagedDeliveries.Select(delivery => delivery.TargetId).Order()
            );

            return Task.CompletedTask;
        });

        await scheduler.ScheduleDueAsync(cancellationToken);

        deliveryRepository.Received(1).AddRange(Arg.Any<IEnumerable<Delivery>>());
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await unitOfWork.Received().SaveChangesAsync(cancellationToken);

        AssertDelivery(stagedDeliveries, firstTarget, dailyReminder, dailyScheduledAt);
        AssertDelivery(stagedDeliveries, secondTarget, dailyReminder, dailyScheduledAt);
        AssertDelivery(stagedDeliveries, thirdTarget, oneTimeReminder, oneTimeScheduledAt);
    }

    [Fact]
    public async Task AdvancesScheduleAndSavesWhenTheTeamHasNoTargets()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scheduledAt = UtcNow.AddMinutes(-5);
        var reminder = CreateReminder("Ежедневное напоминание", scheduledAt, RepeatUnit.Day);

        reminderRepository.ListDueAsync(UtcNow, BatchSize, cancellationToken)
            .Returns(new[] { reminder });
        channelRepository.ListTargetsAsync(reminder.TeamId, cancellationToken)
            .Returns(Array.Empty<ChannelTarget>());
        unitOfWork.SaveChangesAsync(cancellationToken).Returns(Task.CompletedTask);

        await scheduler.ScheduleDueAsync(cancellationToken);

        Assert.Equal(1, reminder.NextOccurrenceNumber);
        Assert.Equal(scheduledAt.AddDays(1), reminder.NextFireAt);
        deliveryRepository.DidNotReceive().AddRange(Arg.Any<IEnumerable<Delivery>>());
        await unitOfWork.Received(1).SaveChangesAsync(cancellationToken);
    }

    [Fact]
    public async Task SkipsSavingWhenNoRemindersAreDue()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        reminderRepository.ListDueAsync(UtcNow, BatchSize, cancellationToken)
            .Returns(Array.Empty<Reminder>());

        await scheduler.ScheduleDueAsync(cancellationToken);

        await reminderRepository.Received(1).ListDueAsync(UtcNow, BatchSize, cancellationToken);
        await channelRepository.DidNotReceive().ListTargetsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        deliveryRepository.DidNotReceive().AddRange(Arg.Any<IEnumerable<Delivery>>());
        await unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static Reminder CreateReminder(string title, DateTime scheduledAt, RepeatUnit? repeatUnit = null)
    {
        return new Reminder
        {
            Id = Guid.NewGuid(),
            TeamId = Guid.NewGuid(),
            Title = title,
            StartLocal = DateTime.SpecifyKind(scheduledAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id,
            RepeatUnit = repeatUnit,
            RepeatEvery = repeatUnit.HasValue ? 1 : null,
            NextFireAt = scheduledAt
        };
    }

    private static ChannelTarget CreateTarget(Guid teamId)
    {
        return new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = teamId
        };
    }

    private static void AssertDelivery(
        IEnumerable<Delivery> deliveries,
        ChannelTarget target,
        Reminder reminder,
        DateTime scheduledAt)
    {
        var delivery = Assert.Single(deliveries, item => item.TargetId == target.Id);

        Assert.Equal(reminder.Id, delivery.ReminderId);
        Assert.Equal(reminder.TeamId, delivery.TeamId);
        Assert.Equal(reminder.Title, delivery.Title);
        Assert.Equal(scheduledAt, delivery.ScheduledAt);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(0, delivery.Attempts);
        Assert.Equal(UtcNow, delivery.CreatedAt);
        Assert.Equal(UtcNow, delivery.NextAttemptAt);
    }
}
