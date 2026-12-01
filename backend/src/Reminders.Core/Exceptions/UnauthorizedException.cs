namespace Reminders.Core.Exceptions;

public sealed class UnauthorizedException : AppException
{
    public UnauthorizedException()
        : base(ErrorCodes.InvalidCredentials, "Неверный email или пароль.")
    { }
}
