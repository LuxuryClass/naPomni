using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.SchedulerTests.SchedulerTests;

public class SchedulerPostgresTests : IClassFixture<PostgresFixture>
{
    private static readonly DateTime ScheduledAt = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime UtcNow = ScheduledAt.AddMinutes(5);

    private readonly PostgresFixture fixture;

    public SchedulerPostgresTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task ConcurrentPassesScheduleTheSameOccurrenceOnlyOnce()
    {
        var testCancellationToken = TestContext.Current.CancellationToken;
        var (reminderId, targetIds) = await SeedDueReminderAsync(testCancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testCancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var cancellationToken = timeout.Token;

        var bothPassesReady = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var readyPasses = 0;

        Task WaitForBothPassesAsync(CancellationToken token)
        {
            if (Interlocked.Increment(ref readyPasses) == 2)
                bothPassesReady.TrySetResult();

            return bothPassesReady.Task.WaitAsync(token);
        }

        await using var firstContext = fixture.CreateDbContext();
        await using var secondContext = fixture.CreateDbContext();
        var timeProvider = new FakeTimeProvider(new DateTimeOffset(UtcNow));

        var firstScheduler = CreateScheduler(firstContext, timeProvider, WaitForBothPassesAsync);
        var secondScheduler = CreateScheduler(secondContext, timeProvider, WaitForBothPassesAsync);

        var results = await Task.WhenAll(
            Record.ExceptionAsync(() => firstScheduler.ScheduleDueAsync(cancellationToken)).AsTask(),
            Record.ExceptionAsync(() => secondScheduler.ScheduleDueAsync(cancellationToken)).AsTask()
        );

        Assert.Single(results, exception => exception is null);
        var conflict = Assert.Single(results, exception => exception is not null);
        Assert.IsType<DbUpdateConcurrencyException>(conflict);

        await using var verificationContext = fixture.CreateDbContext();
        var reminder = await verificationContext.Reminders
            .SingleAsync(item => item.Id == reminderId, cancellationToken);
        var deliveries = await verificationContext.Deliveries
            .Where(item => item.ReminderId == reminderId)
            .ToListAsync(cancellationToken);

        Assert.Equal(1, reminder.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt.AddDays(1), reminder.NextFireAt);
        Assert.Equal(targetIds.Order(), deliveries.Select(item => item.TargetId).Order());

        Assert.All(deliveries, delivery =>
        {
            Assert.Equal(DeliveryStatus.Pending, delivery.Status);
            Assert.Equal(ScheduledAt, delivery.ScheduledAt);
        });
    }

    private async Task<(Guid ReminderId, Guid[] TargetIds)> SeedDueReminderAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = fixture.CreateDbContext();

        var author = new User
        {
            Id = Guid.NewGuid(),
            Email = "scheduler-postgres@example.test",
            PasswordHash = "test-hash",
            CreatedAt = ScheduledAt.AddDays(-1)
        };
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Команда планировщика",
            CreatedAt = author.CreatedAt
        };
        var reminder = new Reminder
        {
            Id = Guid.NewGuid(),
            AuthorId = author.Id,
            TeamId = team.Id,
            Title = "Ежедневное напоминание",
            StartLocal = DateTime.SpecifyKind(ScheduledAt, DateTimeKind.Unspecified),
            TimeZoneId = TimeZoneInfo.Utc.Id,
            RepeatUnit = RepeatUnit.Day,
            RepeatEvery = 1,
            NextFireAt = ScheduledAt,
            CreatedAt = author.CreatedAt
        };
        var targets = new[] { "-101", "-102" }
            .Select(address => new ChannelTarget
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                Type = ChannelType.Telegram,
                Address = address,
                Title = $"Тестовый чат {address}",
                CreatedAt = author.CreatedAt
            })
            .ToArray();

        dbContext.AddRange(author, team, reminder);
        dbContext.ChannelTargets.AddRange(targets);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (reminder.Id, targets.Select(target => target.Id).ToArray());
    }

    private static SchedulerService CreateScheduler(
        RemindersDbContext dbContext,
        TimeProvider timeProvider,
        Func<CancellationToken, Task> waitForBothPassesAsync)
    {
        return new SchedulerService(
            new ReminderRepository(dbContext),
            new ChannelRepository(dbContext),
            new DeliveryRepository(dbContext),
            new CoordinatedUnitOfWork(new UnitOfWork(dbContext), waitForBothPassesAsync),
            timeProvider,
            batchSize: 10
        );
    }

    private sealed class CoordinatedUnitOfWork(
        IUnitOfWork unitOfWork,
        Func<CancellationToken, Task> waitForBothPassesAsync
    ) : IUnitOfWork
    {
        public async Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            await waitForBothPassesAsync(cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
