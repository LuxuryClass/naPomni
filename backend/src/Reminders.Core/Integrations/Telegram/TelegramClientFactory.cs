using System.Globalization;
using Telegram.Bot;

namespace Reminders.Core.Integrations.Telegram;

internal static class TelegramClientFactory
{
    public static ITelegramBotClient Create(string? botToken)
    {
        botToken = botToken?.Trim();

        if (string.IsNullOrWhiteSpace(botToken))
            throw new InvalidOperationException("Не задан Telegram__BotToken.");

        var parts = botToken.Split(':', 2);
        if (parts.Length != 2
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var botId)
            || botId <= 0
            || parts[1].Length == 0
            || parts[1].Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
            throw new InvalidOperationException("Некорректный Telegram__BotToken.");

        try
        {
            var options = new TelegramBotClientOptions(botToken) { RetryCount = 0 };
            return new TelegramBotClient(options);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException("Некорректный Telegram__BotToken.");
        }
    }
}
