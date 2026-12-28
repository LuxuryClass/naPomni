namespace Reminders.Core.Config;

public sealed class TelegramReceiverOptions
{
    public const string SectionName = "TelegramReceiver";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan OffsetExpiration { get; set; } = TimeSpan.FromHours(48);
}
