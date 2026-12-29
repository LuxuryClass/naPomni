using Microsoft.Extensions.Logging;
using Reminders.Core.Exceptions;
using Reminders.Core.Utils;
using Telegram.Bot;
using Telegram.Bot.Exceptions;

namespace Reminders.Core.Integrations.Telegram;

internal sealed class TelegramConnector : IChannelConnector
{
    private const int MaxBindingCodeLength = 64;

    private readonly Func<ITelegramBotClient> getBotClient;
    private readonly ILogger<TelegramConnector> logger;

    public TelegramConnector(Func<ITelegramBotClient> getBotClient, ILogger<TelegramConnector> logger)
    {
        ArgumentNullException.ThrowIfNull(getBotClient);
        ArgumentNullException.ThrowIfNull(logger);
        this.getBotClient = getBotClient;
        this.logger = logger;
    }

    public ChannelType Type => ChannelType.Telegram;

    public async Task<Uri> CreateBindingLinkAsync(string code, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        if (code.Length > MaxBindingCodeLength
            || code.Any(character => !char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_')))
            throw new ArgumentException("Некорректный код привязки для Telegram.", nameof(code));

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var bot = await getBotClient().GetMe(cancellationToken);
            if (string.IsNullOrWhiteSpace(bot.Username) || bot.CanJoinGroups is false)
            {
                logger.LogError("У Telegram-бота отсутствует имя пользователя или запрещено добавление в группы.");
                throw new ChannelBindingUnavailableException();
            }

            return new Uri($"https://t.me/{Uri.EscapeDataString(bot.Username)}?startgroup={code}");
        }
        catch (Exception exception) when (exception is RequestException or HttpRequestException
            or TimeoutException or OperationCanceledException or InvalidOperationException)
        {
            cancellationToken.ThrowIfCancellationRequested();
            logger.LogWarning("Не удалось получить данные Telegram-бота. Тип ошибки {ErrorType}.", exception.GetType().Name);
            throw new ChannelBindingUnavailableException(exception);
        }
    }
}
