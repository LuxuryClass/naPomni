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
        _ = await teamRepository.FindByIdForUpdateAsync(teamId, cancellationToken)
            ?? throw new NotFoundException("Команда не найдена.");

        return await RequireMembershipAsync(userId, teamId, cancellationToken);
    }

    public async Task RequireAdministratorForUpdateAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);
        EnsureAdministrator(member);
    }

    public async Task RequireAdministratorAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        EnsureAdministrator(member);
    }

    private static void EnsureAdministrator(TeamMember member)
    {
        if (member.Role != MemberRole.Admin)
            throw new ForbiddenException("Это действие доступно только администратору команды.");
    }
}
