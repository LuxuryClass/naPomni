namespace Reminders.Core.Exceptions;

public abstract class AppException : Exception
{
    public string Code { get; }
    protected AppException(string code, string message, Exception? innerException) : base(message, innerException)
    {
        Code = code;
    }
}

