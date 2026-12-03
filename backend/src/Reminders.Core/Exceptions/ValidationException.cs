namespace Reminders.Core.Exceptions;

public sealed class ValidationException : AppException
{
    public ValidationException(string message)
        : base(ErrorCodes.ValidationFailed, message)
    { }
}
