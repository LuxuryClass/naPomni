using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace Reminders.Core.Integrations.Telegram;

public sealed class TelegramSender : IChannelSender
{
    private readonly ITelegramBotClient botClient;

    public TelegramSender(ITelegramBotClient botClient)
    {
        ArgumentNullException.ThrowIfNull(botClient);
        this.botClient = botClient;
    }

    public async Task<SendResult> SendAsync(
        string address,
        ChannelMessage message,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(message);

        if (!long.TryParse(address, NumberStyles.Integer, CultureInfo.InvariantCulture, out var chatId)
            || chatId == 0)
        {
            return SendResult.PermanentFailure(
                "У чата некорректный Telegram ID.",
                markTargetBroken: true);
        }

        try
        {
            var (text, entities) = TelegramMessageFormatter.Format(message);
            await botClient.SendMessage(chatId, text, entities: entities, cancellationToken: cancellationToken);
            return SendResult.Success();
        }
        catch (RequestException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return TelegramErrorMapper.MapSendFailure(exception);
        }
    }
}
