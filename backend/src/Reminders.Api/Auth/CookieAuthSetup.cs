using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Reminders.Core.Repositories;

namespace Reminders.Api.Auth;

public static class CookieAuthSetup
{
    internal const string CsrfHeaderName = "X-CSRF-Token";

    private const string Scheme = CookieAuthenticationDefaults.AuthenticationScheme;

    public static void AddCookieAuth(this IServiceCollection services, IHostEnvironment environment)
    {
        var development = environment.IsDevelopment();
        var production = environment.IsProduction();
        // За HTTPS-прокси API может получать HTTP. Secure задаём при записи обеих cookie.
        services.Configure<CookiePolicyOptions>(options =>
            options.Secure = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always);

        services.AddAuthentication(Scheme).AddCookie(options =>
        {
            options.Cookie.Name = development ? "naPomni.auth" : "__Host-naPomni.auth";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = production ? SameSiteMode.None : SameSiteMode.Lax;
            if (production)
                options.Cookie.Extensions.Add("Partitioned");
            options.ExpireTimeSpan = TimeSpan.FromDays(7);
            options.SlidingExpiration = true;
            options.Events.OnValidatePrincipal = ValidatePrincipalAsync;
            options.Events.OnRedirectToLogin = context =>
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            };
            options.Events.OnRedirectToAccessDenied = context =>
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            };
        });
        services.AddAuthorization();
        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = development ? "naPomni.csrf" : "__Host-naPomni.csrf";
            options.Cookie.Path = "/";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = production ? SameSiteMode.None : SameSiteMode.Strict;
            if (production)
                options.Cookie.Extensions.Add("Partitioned");
            options.HeaderName = CsrfHeaderName;
            options.SuppressReadingTokenFromFormBody = true;
        });
    }

    public static Task SignInUserAsync(this HttpContext context, Guid userId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId.ToString("D"))], Scheme);
        return context.SignInAsync(Scheme, new ClaimsPrincipal(identity));
    }

    private static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var httpContext = context.HttpContext;
        if (context.Principal.TryGetUserId(out var userId))
        {
            var users = httpContext.RequestServices.GetRequiredService<IUserRepository>();
            if (await users.IsActiveAsync(userId, httpContext.RequestAborted))
                return;
        }

        context.RejectPrincipal();
        await httpContext.SignOutAsync(context.Scheme.Name);
    }
}
