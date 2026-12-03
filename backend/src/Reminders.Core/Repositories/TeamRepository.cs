using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;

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
            .AsTracking()
            .SingleOrDefaultAsync(team => team.Id == teamId, cancellationToken);
    }

    public async Task<IReadOnlyList<TeamMember>> ListMembershipsByUserIdAsync(
        Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.UserId == userId)
            .Include(member => member.Team)
            .ToListAsync(cancellationToken);
    }

    public async Task<TeamMember?> FindMemberAsync(
        Guid teamId, Guid userId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsTracking()
            .SingleOrDefaultAsync(member => member.TeamId == teamId && member.UserId == userId, cancellationToken);
    }

    public async Task<IReadOnlyList<TeamMember>> ListMembersAsync(
        Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.TeamMembers
            .AsNoTracking()
            .Where(member => member.TeamId == teamId)
            .Include(member => member.User)
            .ToListAsync(cancellationToken);
    }

    public void Add(Team team)
    {
        dbContext.Teams.Add(team);
    }

    public void AddMember(TeamMember member)
    {
        dbContext.TeamMembers.Add(member);
    }

    public void RemoveMember(TeamMember member)
    {
        dbContext.TeamMembers.Remove(member);
    }
}
