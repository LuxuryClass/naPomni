namespace Reminders.Core.Exceptions;

public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string InvalidCredentials = "invalid_credentials";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string EmailAlreadyRegistered = "email_already_registered";
    public const string ReminderVersionConflict = "reminder_version_conflict";
    public const string ChannelHasDeliveries = "channel_has_deliveries";
}
