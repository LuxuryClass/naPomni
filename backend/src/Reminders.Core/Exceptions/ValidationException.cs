namespace Reminders.Core.Exceptions;

public sealed class ValidationException : AppException
{
    public ValidationException(string message)
        : this(ErrorCodes.ValidationFailed, message)
    { }

    public ValidationException(string code, string message)
        : base(code, message)
    { }
}
