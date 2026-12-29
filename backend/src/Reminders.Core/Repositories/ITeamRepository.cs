using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public interface ITeamRepository
{
    Task<TeamMember?> FindMembershipWithTeamAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
    Task<Team?> FindByIdForUpdateAsync(Guid teamId, CancellationToken cancellationToken);
    Task<Team?> FindByInviteHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeamMember>> ListMembershipsByUserIdAsync(Guid userId, CancellationToken cancellationToken);

    Task LockUserTeamsAsync(Guid userId, CancellationToken cancellationToken);
    Task<IReadOnlyList<TeamDeactivationInfo>> ListForDeactivationAsync(Guid userId, CancellationToken cancellationToken);
    Task RemoveMembershipsAsync(Guid userId, CancellationToken cancellationToken);

    Task<TeamMember?> FindMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeamMember>> ListMembersAsync(Guid teamId, Guid requesterId, CancellationToken cancellationToken);
    Task<bool> HasOtherActiveAdministratorAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
    Task UpdateSettingsAsync(Team team, CancellationToken cancellationToken);
    Task SetInviteAsync(
        Guid teamId,
        string tokenHash,
        string protectedToken,
        DateTime expiresAt,
        CancellationToken cancellationToken);
    Task ClearInviteAsync(Guid teamId, CancellationToken cancellationToken);
    Task SetMemberRoleAsync(Guid teamId, Guid userId, MemberRole role, CancellationToken cancellationToken);
    Task RemoveMemberAsync(Guid teamId, Guid userId, CancellationToken cancellationToken);
    Task DeleteAsync(Guid teamId, CancellationToken cancellationToken);

    void Add(Team team);

    void AddMember(TeamMember member);
}
