namespace Reminders.Core.Exceptions;

public sealed class NotFoundException : AppException
{
    public NotFoundException(string message)
        : base(ErrorCodes.NotFound, message)
    { }
}   