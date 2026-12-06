using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class TeamAccess
{
    private readonly ITeamRepository teamRepository;

    public TeamAccess(ITeamRepository teamRepository)
    {
        ArgumentNullException.ThrowIfNull(teamRepository);
        this.teamRepository = teamRepository;
    }

    public async Task<TeamMember> RequireMembershipAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindMemberAsync(teamId, userId, cancellationToken)
            ?? throw new ForbiddenException("У вас нет доступа к этой команде.");
    }

    public Task RequireAdministratorAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return RequireAdministratorAsync(
            userId, teamId, "Это действие доступно только администратору команды.", cancellationToken);
    }

    public async Task RequireAdministratorAsync(
        Guid userId, Guid teamId, string forbiddenMessage, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        if (member.Role != MemberRole.Admin)
            throw new ForbiddenException(forbiddenMessage);
    }
}
