using System.ComponentModel.DataAnnotations;
using Reminders.Core.Models;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public class UpdateProfileRequest
{
    [Required(ErrorMessage = "Укажите имя.")]
    [RegularExpression(RequestText.NoControlCharacters, ErrorMessage = "Имя не должно содержать управляющие символы.")]
    [MaxLength(ValidationLimits.FirstNameMaxLength, ErrorMessage = "Имя должно содержать до {1} символов.")]
    public string FirstName
    {
        get;
        set => field = RequestText.TrimToNull(value) ?? string.Empty;
    } = string.Empty;

    [RegularExpression(RequestText.NoControlCharacters, ErrorMessage = "Фамилия не должна содержать управляющие символы.")]
    [MaxLength(ValidationLimits.LastNameMaxLength, ErrorMessage = "Фамилия должна содержать до {1} символов.")]
    public string? LastName
    {
        get;
        set => field = RequestText.TrimToNull(value);
    }
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "Укажите текущий пароль.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Текущий пароль должен содержать до {1} символов.")]
    public string CurrentPassword { get; set; } = null!;

    [Required(ErrorMessage = "Укажите новый пароль.")]
    [MinLength(ValidationLimits.PasswordMinLength, ErrorMessage = "Новый пароль должен содержать не менее {1} символов.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Новый пароль должен содержать до {1} символов.")]
    public string NewPassword { get; set; } = null!;
}

public class DeactivateAccountRequest
{
    [Required(ErrorMessage = "Передайте список назначений администраторов из предпросмотра деактивации.")]
    public Dictionary<Guid, Guid> AdministratorTransfers { get; set; } = null!;
}

public class DeactivationPreviewResponse
{
    public required IReadOnlyList<BlockedTeamResponse> BlockedTeams { get; init; }
    public required IReadOnlyList<AdministratorTransferResponse> AdministratorTransfers { get; init; }
    public bool CanDeactivate => BlockedTeams.Count == 0;
}

public class BlockedTeamResponse
{
    public Guid TeamId { get; init; }
    public required string TeamName { get; init; }
}

public class AdministratorTransferResponse
{
    public Guid TeamId { get; init; }
    public required string TeamName { get; init; }
    public required UserResponse NewAdministrator { get; init; }
}

public class UserResponse
{
    public Guid Id { get; set; }
    public string Email { get; set; } = null!;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    internal static UserResponse FromUser(User user)
    {
        return new UserResponse
        {
            Id = user.Id,
            Email = user.Email,
            FirstName = user.FirstName,
            LastName = user.LastName
        };
    }
}
