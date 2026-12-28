using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public class DeliveryRepository : IDeliveryRepository
{
    private readonly RemindersDbContext dbContext;

    public DeliveryRepository(RemindersDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        this.dbContext = dbContext;
    }

    public void AddRange(IEnumerable<Delivery> deliveries)
    {
        dbContext.Deliveries.AddRange(deliveries);
    }

    public async Task<IReadOnlyList<Delivery>> ClaimDueAsync(
        DateTime utcNow,
        DateTime lockedUntilUtc,
        int batchSize,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(lockedUntilUtc, utcNow);

        return await dbContext.Deliveries
            .FromSql($"""
                WITH due AS (
                    SELECT id
                    FROM deliveries
                    WHERE (status = {(int)DeliveryStatus.Pending} AND next_attempt_at <= {utcNow})
                        OR (status = {(int)DeliveryStatus.Sending} AND locked_until <= {utcNow})
                    ORDER BY next_attempt_at, id
                    LIMIT {batchSize}
                    FOR UPDATE SKIP LOCKED
                )
                UPDATE deliveries AS delivery
                SET status = {(int)DeliveryStatus.Sending},
                    attempts = delivery.attempts + 1,
                    locked_until = {lockedUntilUtc},
                    lease_token = gen_random_uuid()
                FROM due
                WHERE delivery.id = due.id
                RETURNING delivery.*
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TryMarkDeliveredAsync(
        Guid deliveryId, 
        Guid leaseToken,
        DateTime deliveredAtUtc,
        CancellationToken cancellationToken)
    {
        var updatedCount = await FindClaim(deliveryId, leaseToken)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(delivery => delivery.Status, DeliveryStatus.Delivered)
                    .SetProperty(delivery => delivery.DeliveredAt, deliveredAtUtc)
                    .SetProperty(delivery => delivery.LastError, (string?)null)
                    .SetProperty(delivery => delivery.LockedUntil, (DateTime?)null)
                    .SetProperty(delivery => delivery.LeaseToken, (Guid?)null),
                cancellationToken);

        return updatedCount == 1;
    }

    public async Task<bool> TryScheduleRetryAsync(
        Guid deliveryId,
        Guid leaseToken, 
        DateTime nextAttemptAtUtc,
        string error,
        CancellationToken cancellationToken)
    {
        var updatedCount = await FindClaim(deliveryId, leaseToken)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(delivery => delivery.Status, DeliveryStatus.Pending)
                    .SetProperty(delivery => delivery.NextAttemptAt, nextAttemptAtUtc)
                    .SetProperty(delivery => delivery.LastError, error)
                    .SetProperty(delivery => delivery.LockedUntil, (DateTime?)null)
                    .SetProperty(delivery => delivery.LeaseToken, (Guid?)null),
                cancellationToken);

        return updatedCount == 1;
    }

    public async Task<bool> TryMarkFailedAsync(
        Guid deliveryId, 
        Guid leaseToken, 
        string error,
        CancellationToken cancellationToken)
    {
        var updatedCount = await FindClaim(deliveryId, leaseToken)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(delivery => delivery.Status, DeliveryStatus.Failed)
                    .SetProperty(delivery => delivery.LastError, error)
                    .SetProperty(delivery => delivery.LockedUntil, (DateTime?)null)
                    .SetProperty(delivery => delivery.LeaseToken, (Guid?)null),
                cancellationToken);

        return updatedCount == 1;
    }

    public async Task<bool> TryMarkFailedAndSetBrokenReasonAsync(
        Guid deliveryId,
        Guid leaseToken,
        string error,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(error);

        var updatedCount = await dbContext.Database.ExecuteSqlInterpolatedAsync($"""
            WITH failed_delivery AS (
                UPDATE deliveries
                SET status = {(int)DeliveryStatus.Failed},
                    last_error = {error},
                    locked_until = NULL,
                    lease_token = NULL
                WHERE id = {deliveryId}
                    AND status = {(int)DeliveryStatus.Sending}
                    AND lease_token = {leaseToken}
                RETURNING team_id, target_id, last_error
            )
            UPDATE channel_targets AS target
            SET broken_reason = failed.last_error
            FROM failed_delivery AS failed
            WHERE target.team_id = failed.team_id
                AND target.id = failed.target_id
            """, cancellationToken);

        return updatedCount == 1;
    }

    public async Task<IReadOnlyList<Delivery>> ListHistoryAsync(
        Guid teamId, 
        DateTime fromUtc, 
        int limit,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);

        return await dbContext.Deliveries
            .AsNoTracking()
            .Where(delivery => delivery.TeamId == teamId && delivery.ScheduledAt >= fromUtc)
            .OrderByDescending(delivery => delivery.ScheduledAt)
            .ThenByDescending(delivery => delivery.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<Delivery?> FindByIdAsync(Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        return await dbContext.Deliveries
            .AsNoTracking()
            .SingleOrDefaultAsync(delivery => delivery.TeamId == teamId && delivery.Id == deliveryId, cancellationToken);
    }

    public async Task<bool> TryRequeueFailedAsync(
        Guid teamId, 
        Guid deliveryId, 
        int expectedAttempts,
        DateTime nextAttemptAtUtc,
        CancellationToken cancellationToken)
    {
        var updatedCount = await dbContext.Deliveries
            .Where(delivery => delivery.TeamId == teamId
                && delivery.Id == deliveryId
                && delivery.Status == DeliveryStatus.Failed
                && delivery.Attempts == expectedAttempts
                && dbContext.ChannelTargets.Any(target => target.TeamId == delivery.TeamId
                    && target.Id == delivery.TargetId
                    && target.DetachedAt == null))
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(delivery => delivery.Status, DeliveryStatus.Pending)
                .SetProperty(delivery => delivery.NextAttemptAt, nextAttemptAtUtc), cancellationToken);

        return updatedCount == 1;
    }

    private IQueryable<Delivery> FindClaim(Guid deliveryId, Guid leaseToken)
    {
        return dbContext.Deliveries.Where(delivery =>
            delivery.Id == deliveryId
            && delivery.Status == DeliveryStatus.Sending
            && delivery.LeaseToken == leaseToken);
    }
}
