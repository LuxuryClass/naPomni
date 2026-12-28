using System.ComponentModel.DataAnnotations;
using Reminders.Core.Models;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public class UpdateProfileRequest
{
    [Required(ErrorMessage = "Укажите имя.")]
    [MaxLength(ValidationLimits.FirstNameMaxLength, ErrorMessage = "Имя должно содержать до {1} символов.")]
    public string FirstName { get; set; } = null!;

    [MaxLength(ValidationLimits.LastNameMaxLength, ErrorMessage = "Фамилия должна содержать до {1} символов.")]
    public string? LastName { get; set; }
}

public class ChangePasswordRequest
{
    [Required]
    [MaxLength(ValidationLimits.PasswordMaxLength)]
    public string CurrentPassword { get; set; } = null!;

    [Required]
    [MinLength(ValidationLimits.PasswordMinLength)]
    [MaxLength(ValidationLimits.PasswordMaxLength)]
    public string NewPassword { get; set; } = null!;
}

public class DeactivateAccountRequest
{
    [Required]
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
