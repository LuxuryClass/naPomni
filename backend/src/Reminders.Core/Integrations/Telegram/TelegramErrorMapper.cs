using Telegram.Bot.Exceptions;

namespace Reminders.Core.Integrations.Telegram;

internal static class TelegramErrorMapper
{
    public static SendResult MapSendFailure(RequestException exception)
    {
        var apiException = exception as ApiRequestException;
        var errorCode = apiException?.ErrorCode ?? (int?)exception.HttpStatusCode;

        switch (errorCode)
        {
            case 429:
            {
                var retryAfter = apiException?.Parameters?.RetryAfter is int seconds and > 0
                    ? TimeSpan.FromSeconds(seconds)
                    : (TimeSpan?)null;

                return SendResult.TransientFailure("Telegram ограничил частоту отправки.", retryAfter);
            }
            case 401 or 404:
                return SendResult.TransientFailure("Проверьте настройки общего Telegram-бота.");
            case 408 or >= 500:
                return SendResult.TransientFailure("Telegram временно недоступен.");
        }

        if (apiException is null)
        {
            return SendResult.TransientFailure("Не удалось получить ответ от Telegram.");
        }

        if (apiException.Parameters?.MigrateToChatId is not null)
        {
            return SendResult.PermanentFailure(
                "Группа стала супергруппой. Привяжите чат заново.",
                markTargetBroken: true);
        }

        if (IsChatUnavailable(apiException))
        {
            return SendResult.PermanentFailure("У бота нет доступа к чату.", markTargetBroken: true);
        }

        return SendResult.PermanentFailure($"Telegram отклонил сообщение. Код ошибки {apiException.ErrorCode}.");
    }

    private static bool IsChatUnavailable(ApiRequestException exception)
    {
        var description = exception.Message;

        return exception.ErrorCode switch
        {
            400 => description.Contains("chat not found", StringComparison.OrdinalIgnoreCase)
                || description.Contains("not enough rights to send text messages", StringComparison.OrdinalIgnoreCase),
            403 => description.Contains("bot was blocked", StringComparison.OrdinalIgnoreCase)
                || description.Contains("bot was kicked", StringComparison.OrdinalIgnoreCase)
                || description.Contains("bot is not a member", StringComparison.OrdinalIgnoreCase)
                || description.Contains("chat was deleted", StringComparison.OrdinalIgnoreCase)
                || description.Contains("user is deactivated", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }
}
