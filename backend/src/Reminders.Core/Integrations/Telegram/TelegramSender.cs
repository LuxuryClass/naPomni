using System.Globalization;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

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
            var entities = message.TextLink is { } link
                ? new[]
                {
                    new MessageEntity
                    {
                        Type = MessageEntityType.TextLink,
                        Offset = link.Offset,
                        Length = link.Length,
                        Url = link.Url.AbsoluteUri
                    }
                }
                : null;

            await botClient.SendMessage(chatId, message.Text, entities: entities, cancellationToken: cancellationToken);
            return SendResult.Success();
        }
        catch (RequestException exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return TelegramErrorMapper.MapSendFailure(exception);
        }
    }
}
