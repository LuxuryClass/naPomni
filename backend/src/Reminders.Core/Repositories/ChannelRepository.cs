using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public sealed class ChannelRepository : IChannelRepository
{
    private readonly RemindersDbContext dbContext;

    public ChannelRepository(RemindersDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        this.dbContext = dbContext;
    }

    public async Task<ChannelBinding?> FindBindingForUpdateAsync(string codeHash, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Для подтверждения привязки нужна транзакция.");

        var teamId = await dbContext.Database.SqlQuery<Guid?>($"""
            SELECT t.id AS "Value"
            FROM teams AS t
            JOIN channel_bindings AS b ON b.team_id = t.id
            WHERE b.code_hash = {codeHash}
            FOR UPDATE OF t
            """).SingleOrDefaultAsync(cancellationToken);

        if (teamId is null)
            return null;

        return await PendingBindings()
            .AsTracking()
            .SingleOrDefaultAsync(binding => binding.TeamId == teamId && binding.CodeHash == codeHash, cancellationToken);
    }

    public Task<ChannelBinding?> FindBindingForAdministratorAsync(
        Guid userId,
        Guid teamId,
        ChannelType type,
        Guid? bindingId,
        CancellationToken cancellationToken)
    {
        var bindings = dbContext.ChannelBindings.AsNoTracking()
            .Where(binding => binding.TeamId == teamId && binding.Type == type)
            .Where(binding => dbContext.TeamMembers.Any(member => member.TeamId == binding.TeamId
                && member.UserId == userId
                && member.Role == MemberRole.Admin
                && member.User.DeactivatedAt == null));

        if (bindingId is Guid id)
            return bindings.SingleOrDefaultAsync(binding => binding.Id == id, cancellationToken);

        return bindings
            .OrderByDescending(binding => binding.CreatedAt)
            .ThenBy(binding => binding.CancelledAt != null)
            .ThenBy(binding => binding.UsedAt != null || binding.FailureReason != null)
            .ThenByDescending(binding => binding.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public Task<int> CancelPendingBindingsAsync(
        Guid teamId,
        ChannelType type,
        Guid? bindingId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var bindings = PendingBindings()
            .Where(binding => binding.TeamId == teamId && binding.Type == type && binding.ExpiresAt > utcNow);
        if (bindingId.HasValue)
            bindings = bindings.Where(binding => binding.Id == bindingId.Value);

        return bindings.ExecuteUpdateAsync(
            setters => setters.SetProperty(binding => binding.CancelledAt, utcNow),
            cancellationToken);
    }

    public Task<ChannelTarget?> FindTargetAsync(Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        return dbContext.ChannelTargets
            .AsTracking()
            .SingleOrDefaultAsync(
                target => target.TeamId == teamId && target.Id == targetId && target.DetachedAt == null,
                cancellationToken
            );
    }

    public async Task<IReadOnlyList<ChannelTarget>> ListTargetsAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await ActiveTargets(teamId).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChannelTarget>> ListTargetsForMemberAsync(
        Guid userId,
        Guid teamId,
        CancellationToken cancellationToken)
    {
        return await ActiveTargets(teamId)
            .Where(target => dbContext.TeamMembers.Any(member => member.TeamId == target.TeamId
                && member.UserId == userId
                && member.User.DeactivatedAt == null))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> DetachTargetAsync(
        Guid teamId,
        Guid targetId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        var updated = await dbContext.ChannelTargets
            .Where(target => target.TeamId == teamId && target.Id == targetId && target.DetachedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(target => target.DetachedAt, utcNow), cancellationToken);

        return updated == 1;
    }

    public Task<bool> TargetExistsAsync(
        ChannelType type,
        string address,
        CancellationToken cancellationToken)
    {
        return dbContext.ChannelTargets.AnyAsync(
            target => target.Type == type && target.Address == address && target.DetachedAt == null,
            cancellationToken
        );
    }

    public void AddBinding(ChannelBinding binding)
    {
        dbContext.ChannelBindings.Add(binding);
    }

    public void AddTarget(ChannelTarget target)
    {
        dbContext.ChannelTargets.Add(target);
    }

    private IQueryable<ChannelTarget> ActiveTargets(Guid teamId)
    {
        return dbContext.ChannelTargets
            .AsNoTracking()
            .Where(target => target.TeamId == teamId && target.DetachedAt == null);
    }

    private IQueryable<ChannelBinding> PendingBindings()
    {
        return dbContext.ChannelBindings.Where(binding => binding.UsedAt == null
            && binding.CancelledAt == null
            && binding.FailureReason == null);
    }
}
