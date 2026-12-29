using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class TeamAccess
{
    internal const string AccessDeniedMessage = "У вас нет доступа к этой команде.";

    private readonly ITeamRepository teamRepository;

    public TeamAccess(ITeamRepository teamRepository)
    {
        ArgumentNullException.ThrowIfNull(teamRepository);
        this.teamRepository = teamRepository;
    }

    public async Task<TeamMember> RequireMembershipAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindMemberAsync(teamId, userId, cancellationToken)
            ?? throw new ForbiddenException(AccessDeniedMessage);
    }

    public async Task<TeamMember> RequireMembershipForUpdateAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await LockTeamAsync(teamId, cancellationToken);
        return await RequireMembershipAsync(userId, teamId, cancellationToken);
    }

    public async Task<Team> RequireAdministratorForUpdateAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var team = await LockTeamAsync(teamId, cancellationToken);
        await RequireAdministratorAsync(userId, teamId, cancellationToken);
        return team;
    }

    public async Task RequireAdministratorAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        if (member.Role != MemberRole.Admin)
            throw new ForbiddenException("Это действие доступно только администратору команды.");
    }

    private async Task<Team> LockTeamAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken)
            ?? throw new NotFoundException("Команда не найдена.");
    }
}
