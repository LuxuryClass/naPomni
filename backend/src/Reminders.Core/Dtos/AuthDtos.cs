using System.ComponentModel.DataAnnotations;
using Reminders.Core.Validation;

namespace Reminders.Core.Dtos;

public abstract class AuthRequest
{
    [Required(ErrorMessage = "Укажите электронную почту.")]
    [EmailAddress(ErrorMessage = "Укажите корректный адрес электронной почты.")]
    [RegularExpression(RequestText.NoControlCharacters, ErrorMessage = "Email не должен содержать управляющие символы.")]
    [MaxLength(ValidationLimits.EmailMaxLength, ErrorMessage = "Адрес электронной почты должен содержать до {1} символов.")]
    public string Email
    {
        get;
        set => field = RequestText.TrimToNull(value)?.ToLowerInvariant() ?? string.Empty;
    } = string.Empty;
}

public class RegisterRequest : AuthRequest
{
    [Required(ErrorMessage = "Укажите пароль.")]
    [MinLength(ValidationLimits.PasswordMinLength, ErrorMessage = "Пароль должен содержать не менее {1} символов.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Пароль должен содержать до {1} символов.")]
    public string Password { get; set; } = null!;
}

public class LoginRequest : AuthRequest
{
    [Required(ErrorMessage = "Укажите пароль.")]
    [MaxLength(ValidationLimits.PasswordMaxLength, ErrorMessage = "Пароль должен содержать до {1} символов.")]
    public string Password { get; set; } = null!;
}
