using Microsoft.EntityFrameworkCore;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests;

public class DispatcherCrashTests : IClassFixture<PostgresFixture>
{
    private static readonly DateTime UtcNow = new(2026, 1, 15, 10, 0, 0, DateTimeKind.Utc);

    private readonly PostgresFixture fixture;

    public DispatcherCrashTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
    }

    [Fact]
    public async Task ReclaimsExpiredDeliveryAndRejectsResultFromPreviousLease()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var deliveryId = await SeedDeliveryAsync(cancellationToken);
        var firstLockedUntil = UtcNow.AddMinutes(2);

        Guid firstLeaseToken;
        await using (var firstContext = fixture.CreateDbContext())
        {
            var firstRepository = new DeliveryRepository(firstContext);
            var firstClaim = Assert.Single(await firstRepository.ClaimDueAsync(
                UtcNow, firstLockedUntil, 1, cancellationToken
            ));

            Assert.Equal(deliveryId, firstClaim.Id);
            Assert.Equal(DeliveryStatus.Sending, firstClaim.Status);
            Assert.Equal(1, firstClaim.Attempts);
            Assert.Equal(firstLockedUntil, firstClaim.LockedUntil);
            firstLeaseToken = Assert.IsType<Guid>(firstClaim.LeaseToken);
        }

        await using var recoveryContext = fixture.CreateDbContext();
        var recoveryRepository = new DeliveryRepository(recoveryContext);
        var beforeExpiry = firstLockedUntil.AddSeconds(-1);
        var reclaimedAt = firstLockedUntil.AddSeconds(1);
        var newLockedUntil = reclaimedAt.AddMinutes(2);

        Assert.Empty(await recoveryRepository.ClaimDueAsync(
            beforeExpiry, newLockedUntil, 1, cancellationToken));

        var recoveredClaim = Assert.Single(await recoveryRepository.ClaimDueAsync(
            reclaimedAt, newLockedUntil, 1, cancellationToken));
        var newLeaseToken = Assert.IsType<Guid>(recoveredClaim.LeaseToken);

        Assert.Equal(deliveryId, recoveredClaim.Id);
        Assert.Equal(DeliveryStatus.Sending, recoveredClaim.Status);
        Assert.Equal(2, recoveredClaim.Attempts);
        Assert.Equal(newLockedUntil, recoveredClaim.LockedUntil);
        Assert.NotEqual(firstLeaseToken, newLeaseToken);

        await using (var lateResultContext = fixture.CreateDbContext())
        {
            var lateResultRepository = new DeliveryRepository(lateResultContext);
            Assert.False(await lateResultRepository.TryMarkDeliveredAsync(
                deliveryId, firstLeaseToken, reclaimedAt.AddSeconds(1), cancellationToken));
        }

        var currentDelivery = await recoveryContext.Deliveries
            .AsNoTracking()
            .SingleAsync(delivery => delivery.Id == deliveryId, cancellationToken);

        Assert.Equal(DeliveryStatus.Sending, currentDelivery.Status);
        Assert.Equal(newLeaseToken, currentDelivery.LeaseToken);
        Assert.Equal(newLockedUntil, currentDelivery.LockedUntil);
        Assert.Null(currentDelivery.DeliveredAt);

        var deliveredAt = reclaimedAt.AddSeconds(2);
        Assert.True(await recoveryRepository.TryMarkDeliveredAsync(
            deliveryId, newLeaseToken, deliveredAt, cancellationToken));

        var delivered = await recoveryContext.Deliveries
            .AsNoTracking()
            .SingleAsync(delivery => delivery.Id == deliveryId, cancellationToken);

        Assert.Equal(DeliveryStatus.Delivered, delivered.Status);
        Assert.Equal(deliveredAt, delivered.DeliveredAt);
        Assert.Null(delivered.LockedUntil);
        Assert.Null(delivered.LeaseToken);
    }

    private async Task<Guid> SeedDeliveryAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = fixture.CreateDbContext();
        var createdAt = UtcNow.AddMinutes(-1);
        var team = new Team
        {
            Id = Guid.NewGuid(),
            Name = "Команда для проверки восстановления доставки",
            CreatedAt = createdAt
        };
        var target = new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            Type = ChannelType.Telegram,
            Address = "-402",
            Title = "Тестовый чат",
            CreatedAt = createdAt
        };
        var delivery = new Delivery
        {
            Id = Guid.NewGuid(),
            TeamId = team.Id,
            TargetId = target.Id,
            Title = "Тестовая доставка",
            ScheduledAt = UtcNow,
            Status = DeliveryStatus.Pending,
            NextAttemptAt = UtcNow,
            CreatedAt = createdAt
        };

        dbContext.AddRange(team, target, delivery);
        await dbContext.SaveChangesAsync(cancellationToken);
        return delivery.Id;
    }
}
