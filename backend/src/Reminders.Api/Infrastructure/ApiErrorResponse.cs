using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Reminders.Core.Exceptions;

namespace Reminders.Api.Infrastructure;

public sealed class ApiErrorResponse
{
    public string Code { get; }
    public string Message { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public ApiErrorResponse(string code, string message, IReadOnlyDictionary<string, string[]>? errors = null)
    {
        Code = code;
        Message = message;
        Errors = errors;
    }

    internal static ApiErrorResponse FromModelState(ModelStateDictionary modelState)
    {
        const string message = "Проверьте введённые данные.";
        var errors = new Dictionary<string, string[]>();
        foreach (var (key, entry) in modelState)
        {
            if (entry is null || entry.Errors.Count == 0)
                continue;

            if (key.StartsWith("$.", StringComparison.Ordinal))
            {
                var field = JsonNamingPolicy.CamelCase.ConvertName(key[2..]);
                return new ApiErrorResponse(ErrorCodes.ValidationFailed, message, new Dictionary<string, string[]>
                {
                    [field] = ["Некорректный формат значения."]
                });
            }

            if (key.Length == 0 || key.StartsWith('$'))
                return new ApiErrorResponse(ErrorCodes.ValidationFailed, "Передайте корректное тело запроса в формате JSON.");

            errors[key] = entry.Errors
                .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage)
                    ? "Некорректное значение."
                    : error.ErrorMessage)
                .Distinct()
                .ToArray();
        }

        return new ApiErrorResponse(ErrorCodes.ValidationFailed, message, errors);
    }

    internal static ApiErrorResponse FromStatusCode(int statusCode)
    {
        return statusCode switch
        {
            StatusCodes.Status400BadRequest => new(ErrorCodes.ValidationFailed, "Некорректный запрос."),
            StatusCodes.Status401Unauthorized => new("unauthorized", "Войдите в аккаунт."),
            StatusCodes.Status403Forbidden => new(ErrorCodes.Forbidden, "У вас нет доступа к этому ресурсу."),
            StatusCodes.Status404NotFound => new(ErrorCodes.NotFound, "Ресурс не найден."),
            StatusCodes.Status405MethodNotAllowed => new("method_not_allowed", "Метод запроса не поддерживается."),
            StatusCodes.Status413PayloadTooLarge => new("payload_too_large", "Превышен допустимый размер запроса."),
            StatusCodes.Status415UnsupportedMediaType => new("unsupported_media_type", "Формат данных не поддерживается."),
            StatusCodes.Status429TooManyRequests => new("rate_limit_exceeded", "Слишком много запросов. Повторите позже."),
            >= 500 => new("internal_error", "Произошла внутренняя ошибка сервера."),
            _ => new("request_failed", "Не удалось выполнить запрос.")
        };
    }
}
