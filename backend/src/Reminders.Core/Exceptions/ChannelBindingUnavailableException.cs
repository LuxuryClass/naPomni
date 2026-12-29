namespace Reminders.Core.Exceptions;

public sealed class ChannelBindingUnavailableException : AppException
{
    public ChannelBindingUnavailableException(Exception? innerException = null)
        : base(
            ErrorCodes.ChannelBindingUnavailable,
            "Не удалось получить ссылку для подключения чата. Попробуйте позже.",
            innerException)
    { }
}
