using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Reminders.Api.Infrastructure;

namespace Reminders.Api.Auth;

internal sealed class CsrfFilter : IAsyncAuthorizationFilter
{
    private readonly IAntiforgery antiforgery;

    public CsrfFilter(IAntiforgery antiforgery)
    {
        this.antiforgery = antiforgery;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (await antiforgery.IsRequestValidAsync(context.HttpContext))
            return;

        context.Result = new BadRequestObjectResult(
            new ApiErrorResponse("csrf_invalid", "Получите новый CSRF-токен и повторите запрос."));
    }
}
