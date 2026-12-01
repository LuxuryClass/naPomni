namespace Reminders.Core.Exceptions;

public sealed class ConflictException : AppException
{
    public ConflictException(string code, string message, Exception? innerException = null)
        : base(code, message, innerException)
    { }
}
