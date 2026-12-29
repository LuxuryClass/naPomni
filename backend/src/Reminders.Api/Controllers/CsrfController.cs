using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Reminders.Api.Controllers;

[ApiController]
[Route("auth/csrf")]
public sealed class CsrfController : ControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public CsrfTokenResponse GetToken([FromServices] IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        return new CsrfTokenResponse { Token = tokens.RequestToken! };
    }
}

public sealed class CsrfTokenResponse
{
    public required string Token { get; init; }
}
