using Microsoft.EntityFrameworkCore;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests;

public class ParallelDispatchersTests : IClassFixture<PostgresFixture>
{
    private const int BatchSize = 2;
    private static readonly DateTime UtcNow = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture fixture;

    public ParallelDispatchersTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task ClaimsDifferentDeliveriesWhileFirstTransactionHoldsLocks()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var expectedIds = await SeedDeliveriesAsync(cancellationToken);
        var lockedUntil = UtcNow.AddMinutes(2);

        await using var firstContext = fixture.CreateDbContext();
        await using var secondContext = fixture.CreateDbContext();
        var firstRepository = new DeliveryRepository(firstContext);
        var secondRepository = new DeliveryRepository(secondContext);

        await using var firstTransaction = await firstContext.Database
            .BeginTransactionAsync(cancellationToken);

        var firstBatch = await firstRepository.ClaimDueAsync(
            UtcNow, lockedUntil, BatchSize, cancellationToken
        );
        var firstIds = firstBatch.Select(delivery => delivery.Id).ToArray();

        Assert.Equal(expectedIds.Take(BatchSize).Order(), firstIds.Order());

        var visibleStatuses = await secondContext.Deliveries
            .Where(delivery => firstIds.Contains(delivery.Id))
            .Select(delivery => delivery.Status)
            .ToListAsync(cancellationToken);

        Assert.Equal(new[] { DeliveryStatus.Pending, DeliveryStatus.Pending }, visibleStatuses);

        using var secondClaimTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        secondClaimTimeout.CancelAfter(TimeSpan.FromSeconds(10));

        IReadOnlyList<Delivery> secondBatch;
        try
        {
            secondBatch = await secondRepository.ClaimDueAsync(
                UtcNow, lockedUntil, BatchSize, secondClaimTimeout.Token
            );
        }
        catch (OperationCanceledException exception) when (
            secondClaimTimeout.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                "Второй захват не завершился, пока первая транзакция держала блокировки.",
                exception
            );
        }

        Assert.Equal(
            expectedIds.Skip(BatchSize).Order(),
            secondBatch.Select(delivery => delivery.Id).Order()
        );

        await firstTransaction.CommitAsync(cancellationToken);

        await using var verificationContext = fixture.CreateDbContext();
        var savedDeliveries = await verificationContext.Deliveries
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        var claimsById = firstBatch.Concat(secondBatch).ToDictionary(delivery => delivery.Id);

        Assert.Equal(expectedIds.Order(), savedDeliveries.Select(delivery => delivery.Id).Order());
        Assert.All(savedDeliveries, delivery =>
        {
            Assert.Equal(DeliveryStatus.Sending, delivery.Status);
            Assert.Equal(1, delivery.Attempts);
            Assert.Equal(lockedUntil, delivery.LockedUntil);
            Assert.NotNull(delivery.LeaseToken);
            Assert.Equal(claimsById[delivery.Id].LeaseToken, delivery.LeaseToken);
        });
    }

    private async Task<Guid[]> SeedDeliveriesAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = fixture.CreateDbContext();
        var createdAt = UtcNow.AddMinutes(-10);
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Команда для проверки захвата доставок",
            CreatedAt = createdAt
        };
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = ChannelType.Telegram,
            Address = "-401",
            Title = "Тестовый чат",
            CreatedAt = createdAt
        };
        var deliveries = Enumerable.Range(0, 4)
            .Select(index => new Delivery
            {
                Id = Guid.NewGuid(),
                TeamId = team.Id,
                TargetId = target.Id,
                Title = $"Тестовая доставка {index + 1}",
                ScheduledAt = createdAt,
                Status = DeliveryStatus.Pending,
                NextAttemptAt = UtcNow.AddMinutes(index - 3),
                CreatedAt = createdAt
            })
            .ToArray();

        dbContext.AddRange(team, target);
        dbContext.Deliveries.AddRange(deliveries);
        await dbContext.SaveChangesAsync(cancellationToken);

        return deliveries.Select(delivery => delivery.Id).ToArray();
    }
}
