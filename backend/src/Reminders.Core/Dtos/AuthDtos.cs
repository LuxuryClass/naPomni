using System.ComponentModel.DataAnnotations;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public class RegisterRequest
{
    [Required(ErrorMessage = "Укажите электронную почту.")]
    [EmailAddress(ErrorMessage = "Укажите корректный адрес электронной почты.")]
    [MaxLength(ValidationLimits.EmailMaxLength, ErrorMessage = "Адрес электронной почты должен содержать до {1} символов.")]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "Укажите пароль.")]
    [MinLength(ValidationLimits.PasswordMinLength, ErrorMessage = "Пароль должен содержать не менее {1} символов.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Пароль должен содержать до {1} символов.")]
    public string Password { get; set; } = null!;
}

public class LoginRequest
{
    [Required(ErrorMessage = "Укажите электронную почту.")]
    [EmailAddress(ErrorMessage = "Укажите корректный адрес электронной почты.")]
    [MaxLength(ValidationLimits.EmailMaxLength, ErrorMessage = "Адрес электронной почты должен содержать до {1} символов.")]
    public string Email { get; set; } = null!;

    [Required(ErrorMessage = "Укажите пароль.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Пароль должен содержать до {1} символов.")]
    public string Password { get; set; } = null!;
}
