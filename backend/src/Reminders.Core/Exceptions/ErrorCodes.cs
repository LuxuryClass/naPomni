namespace Reminders.Core.Exceptions;

public static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string InvalidCredentials = "invalid_credentials";
    public const string InvalidCurrentPassword = "invalid_current_password";
    public const string UserUpdateConflict = "user_update_conflict";
    public const string DeactivationBlocked = "deactivation_blocked";
    public const string DeactivationPreviewChanged = "deactivation_preview_changed";
    public const string Forbidden = "forbidden";
    public const string NotFound = "not_found";
    public const string EmailAlreadyRegistered = "email_already_registered";
    public const string ReminderVersionConflict = "reminder_version_conflict";
    public const string ChannelAlreadyConnected = "channel_already_connected";
    public const string ChannelBindingConflict = "channel_binding_conflict";
    public const string ChannelBindingUnavailable = "channel_binding_unavailable";
    public const string ChannelDetached = "channel_detached";
    public const string TeamLastAdministrator = "team_last_administrator";
    public const string InviteTokenUnavailable = "invite_token_unavailable";
    public const string DeliveryRetryConflict = "delivery_retry_conflict";
}
