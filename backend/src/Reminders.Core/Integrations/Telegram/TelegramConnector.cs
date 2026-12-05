using Reminders.Core.Utils;
using Telegram.Bot;

namespace Reminders.Core.Integrations.Telegram;

internal sealed class TelegramConnector : IChannelConnector
{
    private const int MaxBindingCodeLength = 64;

    private readonly Func<ITelegramBotClient> getBotClient;

    public TelegramConnector(Func<ITelegramBotClient> getBotClient)
    {
        ArgumentNullException.ThrowIfNull(getBotClient);
        this.getBotClient = getBotClient;
    }

    public ChannelType Type => ChannelType.Telegram;

    public async Task<Uri> CreateBindingLinkAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (code.Length > MaxBindingCodeLength
            || code.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
            throw new ArgumentException("Некорректный код привязки для Telegram.", nameof(code));

        var bot = await getBotClient().GetMe(cancellationToken);
        if (string.IsNullOrWhiteSpace(bot.Username))
            throw new InvalidOperationException("У Telegram-бота отсутствует имя пользователя.");

        if (bot.CanJoinGroups is false)
            throw new InvalidOperationException("В настройках Telegram-бота отключено добавление в группы.");

        return new Uri($"https://t.me/{Uri.EscapeDataString(bot.Username)}?startgroup={code}");
    }
}
