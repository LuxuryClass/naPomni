using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public sealed class TeamDeactivationInfo
{
    public Guid TeamId { get; init; }
    public required string TeamName { get; init; }
    public MemberRole Role { get; init; }
    public bool HasOtherActiveAdministrator { get; init; }
    public User? EarliestOtherActiveMember { get; init; }
}
