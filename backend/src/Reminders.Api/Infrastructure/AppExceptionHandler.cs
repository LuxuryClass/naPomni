using Microsoft.AspNetCore.Diagnostics;
using Reminders.Core.Exceptions;

namespace Reminders.Api.Infrastructure;

internal sealed class AppExceptionHandler : IExceptionHandler
{
    private readonly ILogger<AppExceptionHandler> logger;

    public AppExceptionHandler(ILogger<AppExceptionHandler> logger)
    {
        this.logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (httpContext.Response.HasStarted || httpContext.RequestAborted.IsCancellationRequested)
            return false;

        var statusCode = exception switch
        {
            ValidationException => StatusCodes.Status400BadRequest,
            UnauthorizedException => StatusCodes.Status401Unauthorized,
            ForbiddenException => StatusCodes.Status403Forbidden,
            NotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            ChannelBindingUnavailableException => StatusCodes.Status503ServiceUnavailable,
            BadHttpRequestException badRequest => badRequest.StatusCode,
            _ => StatusCodes.Status500InternalServerError
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
            logger.LogError(exception, "Непредвиденная ошибка при обработке запроса {TraceId}.", httpContext.TraceIdentifier);

        var response = exception is AppException error && statusCode != StatusCodes.Status500InternalServerError
            ? new ApiErrorResponse(error.Code, error.Message)
            : ApiErrorResponse.FromStatusCode(statusCode);

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(response, cancellationToken);
        return true;
    }
}
