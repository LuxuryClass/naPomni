using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public class TeamRepository : ITeamRepository
{
    private readonly RemindersDbContext dbContext;

    public TeamRepository(RemindersDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<Team?> FindByIdAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.Teams
            .AsNoTracking()
            .SingleOrDefaultAsync(team => team.Id == teamId, cancellationToken);
    }

    public async Task<Team?> FindByInviteHashAsync(string tokenHash, CancellationToken cancellationToken)
    {
        return await dbContext.Teams
            .AsNoTracking()
            .SingleOrDefaultAsync(team => team.InviteTokenHash == tokenHash, cancellationToken);
    }

    public async Task<Team?> FindByIdForUpdateAsync(Guid teamId, CancellationToken cancellationToken)
    {
        // После ожидания блокировки нужны свежие данные команды из БД.
        return await dbContext.Teams
            .FromSql($"SELECT * FROM teams WHERE id = {teamId} FOR UPDATE")
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<TeamMember>> ListMembershipsByUserIdAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Include(member => member.Team)
            .ToListAsync(cancellationToken);
    }

    public async Task<TeamMember?> FindMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsNoTracking()
            .SingleOrDefaultAsync(member => member.TeamId == teamId && member.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<TeamMember>> ListMembersAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.TeamId == teamId)
            .Include(member => member.User)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> HasOtherActiveAdministratorAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers.AnyAsync(member =>
            member.TeamId == teamId
            && member.UserId != userId
            && member.Role == MemberRole.Admin
            && member.User.DeactivatedAt == null,
            cancellationToken);
    }

    public async Task UpdateSettingsAsync(Team team, CancellationToken cancellationToken)
    {
        await dbContext.Teams.Where(entity => entity.Id == team.Id)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(entity => entity.Name, team.Name)
                .SetProperty(entity => entity.Color, team.Color)
                .SetProperty(entity => entity.Icon, team.Icon), cancellationToken);
    }

    public async Task DeleteAsync(Guid teamId, CancellationToken cancellationToken)
    {
        await dbContext.Teams.Where(team => team.Id == teamId).ExecuteDeleteAsync(cancellationToken);
    }

    public async Task SetInviteAsync(
        Guid teamId,
        string tokenHash,
        string protectedToken,
        DateTime expiresAt,
        CancellationToken cancellationToken)
    {
        await dbContext.Teams.Where(team => team.Id == teamId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(team => team.InviteTokenHash, tokenHash)
                .SetProperty(team => team.ProtectedInviteToken, protectedToken)
                .SetProperty(team => team.InviteExpiresAt, expiresAt), cancellationToken);
    }

    public async Task ClearInviteAsync(Guid teamId, CancellationToken cancellationToken)
    {
        await dbContext.Teams.Where(team => team.Id == teamId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(team => team.InviteTokenHash, (string?)null)
                .SetProperty(team => team.ProtectedInviteToken, (string?)null)
                .SetProperty(team => team.InviteExpiresAt, (DateTime?)null), cancellationToken);
    }

    public async Task SetMemberRoleAsync(Guid teamId, Guid userId, MemberRole role, CancellationToken cancellationToken)
    {
        await dbContext.TeamMembers.Where(member => member.TeamId == teamId && member.UserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(member => member.Role, role), cancellationToken);
    }

    public async Task RemoveMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        await dbContext.TeamMembers.Where(member => member.TeamId == teamId && member.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public void Add(Team team)
    {
        dbContext.Teams.Add(team);
    }

    public void AddMember(TeamMember member)
    {
        var trackedMember = dbContext.ChangeTracker.Entries<TeamMember>().SingleOrDefault(entry =>
            entry.State == EntityState.Unchanged
            && entry.Entity.TeamId == member.TeamId
            && entry.Entity.UserId == member.UserId);
        if (trackedMember is not null)
            trackedMember.State = EntityState.Detached;

        dbContext.TeamMembers.Add(member);
    }
}
