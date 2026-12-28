using System.Globalization;
using Reminders.Core.Utils;
using Telegram.Bot;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace Reminders.Core.Integrations.Telegram;

internal sealed class TelegramUpdatesReader : IChannelUpdatesReader
{
    private const int PollTimeoutSeconds = 20;
    private const int MaxBindingCodeLength = 64;
    private const long SupergroupIdOffset = 1_000_000_000_000;
    private const long MinSupergroupId = -1_997_852_516_352;

    private readonly ITelegramBotClient botClient;

    public TelegramUpdatesReader(ITelegramBotClient botClient)
    {
        ArgumentNullException.ThrowIfNull(botClient);
        this.botClient = botClient;
    }

    public async Task<IReadOnlyList<ChannelUpdate>> ReadAsync(long? offset, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset.GetValueOrDefault());

        var updates = await botClient.GetUpdates(
            offset: checked((int?)offset),
            timeout: PollTimeoutSeconds,
            allowedUpdates: [UpdateType.Message],
            cancellationToken: cancellationToken);

        var result = new List<ChannelUpdate>(updates.Length);
        string? botUsername = null;

        foreach (var update in updates)
        {
            var binding = ParseBinding(update.Message, out var recipient);

            if (binding is not null && recipient is not null)
            {
                botUsername ??= (await botClient.GetMe(cancellationToken)).Username
                    ?? throw new InvalidOperationException("У Telegram-бота отсутствует имя пользователя.");

                if (!string.Equals(recipient, botUsername, StringComparison.OrdinalIgnoreCase))
                    binding = null;
            }

            result.Add(new ChannelUpdate(update.Id, binding));
        }

        return result;
    }

    private static ChannelBindingRequest? ParseBinding(Message? message, out string? recipient)
    {
        recipient = null;

        if (message?.Chat.Type is not (ChatType.Group or ChatType.Supergroup)
            || message.Text is not string text
            || !text.StartsWith('/'))
            return null;

        var parts = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2 || parts[1].Length > MaxBindingCodeLength)
            return null;

        var command = parts[0].Split('@', 2);
        if (command[0] != "/start" || (command.Length == 2 && command[1].Length == 0))
            return null;

        recipient = command.Length == 2 ? command[1] : null;

        var address = message.Chat.Id.ToString(CultureInfo.InvariantCulture);
        var title = string.IsNullOrWhiteSpace(message.Chat.Title) ? address : message.Chat.Title;

        return new ChannelBindingRequest(ChannelType.Telegram, address, title, parts[1], GetChatLink(message));
    }

    private static string? GetChatLink(Message message)
    {
        var chat = message.Chat;
        if (chat.Username is { Length: > 0 } username
            && username.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'))
            return $"https://t.me/{username}";

        if (chat.Type != ChatType.Supergroup
            || chat.Id < MinSupergroupId
            || chat.Id >= -SupergroupIdOffset
            || message.Id <= 0)
            return null;

        var channelId = -chat.Id - SupergroupIdOffset;
        return FormattableString.Invariant($"https://t.me/c/{channelId}/{message.Id}");
    }
}
