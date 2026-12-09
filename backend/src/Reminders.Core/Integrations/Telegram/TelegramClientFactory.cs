using Telegram.Bot;

namespace Reminders.Core.Integrations.Telegram;

internal static class TelegramClientFactory
{
    public static ITelegramBotClient Create(string? botToken)
    {
        botToken = botToken?.Trim();

        if (string.IsNullOrWhiteSpace(botToken))
            throw new InvalidOperationException("Не задан Telegram__BotToken.");

        if (botToken.EndsWith(':'))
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
