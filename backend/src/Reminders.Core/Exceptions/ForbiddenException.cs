namespace Reminders.Core.Exceptions;

public sealed class ForbiddenException : AppException
{
    public ForbiddenException(string message)
        : base(ErrorCodes.Forbidden, message)
    { }
}