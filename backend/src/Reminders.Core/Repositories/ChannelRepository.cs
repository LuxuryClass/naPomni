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

    public Task<ChannelBinding?> FindBindingByCodeHashAsync(string codeHash, CancellationToken cancellationToken)
    {
        return dbContext.ChannelBindings.
            SingleOrDefaultAsync(
                binding => binding.CodeHash == codeHash,
                cancellationToken
            );
    }

    public Task<ChannelTarget?> FindTargetAsync(Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        return dbContext.ChannelTargets
            .SingleOrDefaultAsync(
                target => target.TeamId == teamId && target.Id == targetId,
                cancellationToken
            );
    }

    public async Task<IReadOnlyList<ChannelTarget>> ListTargetsAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.ChannelTargets
            .Where(target => target.TeamId == teamId)
            .ToListAsync(cancellationToken);
    }

    public Task<bool> TargetExistsAsync(
        ChannelType type,
        string address,
        CancellationToken cancellationToken)
    {
        return dbContext.ChannelTargets.AnyAsync(
            target => target.Type == type && target.Address == address,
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

    public void RemoveTarget(ChannelTarget target)
    {
        dbContext.ChannelTargets.Remove(target);
    }
}
