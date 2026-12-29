using System.ComponentModel.DataAnnotations;
using Reminders.Core.Utils;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public abstract class TeamSettingsRequest
{
    [Required(ErrorMessage = "Укажите название команды.")]
    [MaxLength(ValidationLimits.TeamNameMaxLength, ErrorMessage = "Название команды должно содержать до {1} символов.")]
    public string Name
    {
        get;
        set => field = value?.Trim() ?? string.Empty;
    } = string.Empty;

    [MinLength(1, ErrorMessage = "Для сброса цвета передайте null.")]
    [RegularExpression("#[0-9A-Fa-f]{6}", ErrorMessage = "Укажите цвет в формате #RRGGBB.")]
    public string? Color { get; set; }

    [AllowedValues(null, "rocket", "code", "star", "briefcase", "heart", ErrorMessage = "Неизвестная иконка команды.")]
    public string? Icon { get; set; }
}

public class TeamCreateRequest : TeamSettingsRequest { }

public class TeamUpdateRequest : TeamSettingsRequest { }

public class ChangeMemberRoleRequest
{
    [Required(ErrorMessage = "Укажите роль участника.")]
    public MemberRole? Role { get; set; }
}

public class TeamResponse
{
    public Guid TeamId { get; set; }
    public string Name { get; set; } = null!;
    public string? Color { get; set; }
    public string? Icon { get; set; }
    public MemberRole Role { get; set; }
}

public class TeamMemberResponse
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = null!;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public MemberRole Role { get; set; }
}

public class TeamInviteTokenRequest
{
    [Required(ErrorMessage = "Укажите токен приглашения.")]
    public string Token { get; set; } = null!;
}

public class TeamInvitePreviewResponse
{
    public Guid TeamId { get; set; }
    public string Name { get; set; } = null!;
    public string? Color { get; set; }
    public string? Icon { get; set; }
}

public class TeamInviteResponse
{
    public required Guid TeamId { get; init; }
    public required TeamInviteStatus Status { get; init; }
    public string? Token { get; init; }
    public DateTime? ExpiresAt { get; init; }

    internal static TeamInviteResponse Active(Guid teamId, string token, DateTime expiresAt)
    {
        return new TeamInviteResponse
        {
            TeamId = teamId,
            Status = TeamInviteStatus.Active,
            Token = token,
            ExpiresAt = expiresAt
        };
    }
}
