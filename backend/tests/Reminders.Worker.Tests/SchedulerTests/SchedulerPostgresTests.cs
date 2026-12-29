using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Time.Testing;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Services.Background;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.SchedulerTests;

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
        var (reminderId, targetId) = await SeedDueReminderAsync(testCancellationToken);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(testCancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var cancellationToken = timeout.Token;

        await using var firstContext = fixture.CreateDbContext();
        await using var secondContext = fixture.CreateDbContext();
        var secondScheduler = CreateScheduler(secondContext);

        // Второй Worker должен завершить проход, пока первый ещё держит блокировку.
        var secondPassFinished = false;
        var coordinated = new CoordinatedUnitOfWork(new UnitOfWork(firstContext), async token =>
        {
            await secondScheduler.ScheduleDueAsync(token);
            Assert.Empty(await secondContext.Deliveries.ToListAsync(token));
            secondPassFinished = true;
        });

        await CreateScheduler(firstContext, coordinated).ScheduleDueAsync(cancellationToken);
        Assert.True(secondPassFinished);

        await using var verificationContext = fixture.CreateDbContext();
        var reminder = await verificationContext.Reminders
            .SingleAsync(item => item.Id == reminderId, cancellationToken);
        var deliveries = await verificationContext.Deliveries
            .Where(item => item.ReminderId == reminderId)
            .ToListAsync(cancellationToken);

        Assert.Equal(1, reminder.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt.AddDays(1), reminder.NextFireAt);

        var delivery = Assert.Single(deliveries);
        Assert.Equal(targetId, delivery.TargetId);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(ScheduledAt, delivery.ScheduledAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LateCompletionOnlySkipsTheMarkedOccurrence(bool reopened)
    {
        var token = TestContext.Current.CancellationToken;
        var (reminderId, targetId) = await SeedDueReminderAsync(token);

        await using (var api = fixture.CreateDbContext())
        {
            var reminder = await api.Reminders.SingleAsync(token);
            api.ReminderCompletions.Add(new ReminderCompletion
            {
                ReminderId = reminderId,
                OccurrenceDate = DateOnly.FromDateTime(ScheduledAt),
                CompletedById = reminder.AuthorId,
                CompletedAt = ScheduledAt.AddMinutes(1),
                ReopenedAt = reopened ? ScheduledAt.AddMinutes(2) : null
            });
            await api.SaveChangesAsync(token);
        }

        await using (var first = fixture.CreateDbContext())
            await CreateScheduler(first).ScheduleDueAsync(token);

        await using var next = fixture.CreateDbContext();
        Assert.Empty(await next.Deliveries.ToListAsync(token));
        var updated = await next.Reminders.AsNoTracking().SingleAsync(token);
        Assert.Equal(1, updated.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt.AddDays(1), updated.NextFireAt);

        await CreateScheduler(next, now: UtcNow.AddDays(1)).ScheduleDueAsync(token);

        await using var verification = fixture.CreateDbContext();
        var delivery = await verification.Deliveries.SingleAsync(token);
        Assert.Equal(reminderId, delivery.ReminderId);
        Assert.Equal(targetId, delivery.TargetId);
        Assert.Equal(ScheduledAt.AddDays(1), delivery.ScheduledAt);
    }

    [Fact]
    public async Task SkipsReminderLockedByApiThenReadsCommittedCompletion()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var token = timeout.Token;
        var (reminderId, _) = await SeedDueReminderAsync(token);

        await using (var api = fixture.CreateDbContext())
        {
            var teamId = await api.Teams.Select(team => team.Id).SingleAsync(token);
            var repository = new ReminderRepository(api);
            await using var transaction = await api.Database.BeginTransactionAsync(token);
            var reminder = await repository.FindByIdForUpdateAsync(teamId, reminderId, token);
            Assert.NotNull(reminder);

            // API удерживает строку напоминания, но отметки в БД ещё нет.
            await using var worker = fixture.CreateDbContext();
            await CreateScheduler(worker).ScheduleDueAsync(token);
            Assert.Empty(await worker.Deliveries.ToListAsync(token));
            Assert.Equal(ScheduledAt, (await worker.Reminders.AsNoTracking().SingleAsync(token)).NextFireAt);

            repository.AddCompletion(new ReminderCompletion
            {
                ReminderId = reminderId,
                OccurrenceDate = DateOnly.FromDateTime(ScheduledAt),
                CompletedById = reminder.AuthorId,
                CompletedAt = UtcNow
            });
            await api.SaveChangesAsync(token);
            await transaction.CommitAsync(token);
        }

        await using var next = fixture.CreateDbContext();
        await CreateScheduler(next).ScheduleDueAsync(token);

        await using var verification = fixture.CreateDbContext();
        Assert.Empty(await verification.Deliveries.ToListAsync(token));
        var updated = await verification.Reminders.SingleAsync(token);
        Assert.Equal(1, updated.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt.AddDays(1), updated.NextFireAt);
    }

    [Fact]
    public async Task FailureAfterSaveRollsBackScheduleAndDeliveryAndAllowsRetry()
    {
        var token = TestContext.Current.CancellationToken;
        await SeedDueReminderAsync(token);
        var failure = new InvalidOperationException("Сбой перед фиксацией транзакции.");

        await using (var first = fixture.CreateDbContext())
        {
            first.SavedChanges += (_, _) => throw failure;
            var error = await Assert.ThrowsAsync<InvalidOperationException>(
                () => CreateScheduler(first).ScheduleDueAsync(token));
            Assert.Same(failure, error);
            Assert.Null(first.Database.CurrentTransaction);
        }

        await using var retry = fixture.CreateDbContext();
        var reminder = await retry.Reminders.AsNoTracking().SingleAsync(token);
        Assert.Equal(0, reminder.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt, reminder.NextFireAt);
        Assert.Empty(await retry.Deliveries.ToListAsync(token));

        await CreateScheduler(retry).ScheduleDueAsync(token);

        await using var verification = fixture.CreateDbContext();
        Assert.Equal(ScheduledAt, (await verification.Deliveries.SingleAsync(token)).ScheduledAt);
        Assert.Equal(ScheduledAt.AddDays(1), (await verification.Reminders.SingleAsync(token)).NextFireAt);
    }

    [Fact]
    public async Task LateConnectionSkipsMissedOccurrenceButReceivesTheNextOne()
    {
        var token = TestContext.Current.CancellationToken;
        var (reminderId, targetId) = await SeedDueReminderAsync(token, ScheduledAt.AddHours(1));

        await using (var first = fixture.CreateDbContext())
            await CreateScheduler(first, now: ScheduledAt.AddHours(2)).ScheduleDueAsync(token);

        await using var next = fixture.CreateDbContext();
        Assert.Empty(await next.Deliveries.ToListAsync(token));
        var updated = await next.Reminders.AsNoTracking().SingleAsync(token);
        Assert.Equal(1, updated.NextOccurrenceNumber);
        Assert.Equal(ScheduledAt.AddDays(1), updated.NextFireAt);

        await CreateScheduler(next, now: ScheduledAt.AddDays(1)).ScheduleDueAsync(token);

        await using var verification = fixture.CreateDbContext();
        var delivery = await verification.Deliveries.SingleAsync(token);
        Assert.Equal(reminderId, delivery.ReminderId);
        Assert.Equal(targetId, delivery.TargetId);
        Assert.Equal(ScheduledAt.AddDays(1), delivery.ScheduledAt);
    }

    private async Task<(Guid ReminderId, Guid TargetId)> SeedDueReminderAsync(
        CancellationToken cancellationToken, DateTime? targetCreatedAt = null)
    {
        await using var dbContext = fixture.CreateDbContext();

        // Контейнер общий для всех сценариев этого класса.
        await dbContext.Teams.ExecuteDeleteAsync(cancellationToken);
        await dbContext.Users.ExecuteDeleteAsync(cancellationToken);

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
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = ChannelType.Telegram,
            Address = "-101",
            Title = "Чат команды",
            CreatedAt = targetCreatedAt ?? author.CreatedAt
        };

        dbContext.AddRange(author, team, reminder, target);
        await dbContext.SaveChangesAsync(cancellationToken);

        return (reminder.Id, target.Id);
    }

    private static SchedulerService CreateScheduler(
        RemindersDbContext dbContext,
        ITransactionalUnitOfWork? unitOfWork = null,
        DateTime? now = null)
    {
        return new SchedulerService(
            new ReminderRepository(dbContext),
            new ChannelRepository(dbContext),
            new DeliveryRepository(dbContext),
            unitOfWork ?? new UnitOfWork(dbContext),
            new FakeTimeProvider(new DateTimeOffset(now ?? UtcNow)),
            batchSize: 10
        );
    }

    private sealed class CoordinatedUnitOfWork(
        ITransactionalUnitOfWork unitOfWork,
        Func<CancellationToken, Task> beforeSaveAsync
    ) : ITransactionalUnitOfWork
    {
        public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
        {
            return unitOfWork.BeginTransactionAsync(cancellationToken);
        }

        public async Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            await beforeSaveAsync(cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
    }
}
