namespace Reminders.Core.Exceptions;

public abstract class AppException : Exception
{
    public string Code { get; }

    protected AppException(string code, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Code = code;
    }
}

