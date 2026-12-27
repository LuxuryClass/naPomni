using System.ComponentModel.DataAnnotations;
using Reminders.Core.Models;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public class UpdateProfileRequest
{
    [MaxLength(ValidationLimits.DisplayNameMaxLength)]
    public required string? DisplayName { get; set; }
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

public class UserResponse
{
    public Guid Id { get; set; }
    public string Email { get; set; } = null!;
    public string? DisplayName { get; set; }

    internal static UserResponse FromUser(User user)
    {
        return new UserResponse { Id = user.Id, Email = user.Email, DisplayName = user.DisplayName };
    }
}
