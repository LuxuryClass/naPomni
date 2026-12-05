using System.Globalization;

namespace Reminders.Core.Integrations.Telegram;

internal static class TelegramMessageFormatter
{
    public static ChannelMessage Format(
        string title,
        DateTimeOffset scheduledAt,
        Uri? reminderUri = null,
        bool includeOffset = false)
    {
        var dateFormat = includeOffset ? "dd.MM.yyyy HH:mm zzz" : "dd.MM.yyyy HH:mm";
        var scheduledTime = scheduledAt.ToString(dateFormat, CultureInfo.InvariantCulture);
        var text = $"🔔 Напоминание: {title}\n\n🕒 Время: {scheduledTime}";

        if (reminderUri is not null)
            return new ChannelMessage($"{text}\n\n🔗 ", "Открыть в naPomni", reminderUri);

        return new ChannelMessage(text);
    }
}
