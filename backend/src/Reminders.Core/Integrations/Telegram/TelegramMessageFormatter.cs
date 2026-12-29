using System.Globalization;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Reminders.Core.Integrations.Telegram;

internal static class TelegramMessageFormatter
{
    private const string LinkText = "Открыть в naPomni";

    public static (string Text, MessageEntity[]? Entities) Format(ChannelMessage message)
    {
        var dateFormat = message.IsFallbackTime ? "dd.MM.yyyy HH:mm zzz" : "dd.MM.yyyy HH:mm";
        var scheduledTime = message.ScheduledAt.ToString(dateFormat, CultureInfo.InvariantCulture);
        var text = $"🔔 Напоминание: {message.Title}\n\n🕒 Время: {scheduledTime}";

        if (message.ReminderUri is null)
            return (text, null);

        var prefix = $"{text}\n\n🔗 ";
        var link = new MessageEntity
        {
            Type = MessageEntityType.TextLink,
            Offset = prefix.Length,
            Length = LinkText.Length,
            Url = message.ReminderUri.AbsoluteUri
        };

        return (prefix + LinkText, [link]);
    }
}
