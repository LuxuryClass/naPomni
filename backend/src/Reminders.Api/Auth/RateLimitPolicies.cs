using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;

namespace Reminders.Api.Auth;

internal static class RateLimitPolicies
{
    public const string Login = "login";
    public const string Register = "register";
    public const string ChangePassword = "change-password";

    public static void AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("RateLimiting");
        var apiLimit = ReadLimit(settings, "ApiPerMinute", 120);
        var loginLimit = ReadLimit(settings, "LoginPerMinute", 10);
        var registerLimit = ReadLimit(settings, "RegisterPerMinute", 5);
        var passwordLimit = ReadLimit(settings, "ChangePasswordPerMinute", 5);

        ConfigureTrustedProxies(services, settings);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                var headers = context.HttpContext.Response.Headers;
                headers.CacheControl = "no-store";
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    var seconds = Math.Max(1, Math.Ceiling(retryAfter.TotalSeconds));
                    headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                }

                return ValueTask.CompletedTask;
            };

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
            {
                var metadata = context.GetEndpoint()?.Metadata;
                if (metadata?.GetMetadata<ControllerActionDescriptor>() is null
                    || metadata.GetMetadata<EnableRateLimitingAttribute>() is not null)
                    return RateLimitPartition.GetNoLimiter("unlimited");

                return PerMinute(GetUserOrAddress(context), apiLimit);
            });
            options.AddPolicy(Login, context => PerMinute(GetAddress(context), loginLimit));
            options.AddPolicy(Register, context => PerMinute(GetAddress(context), registerLimit));
            options.AddPolicy(ChangePassword, context => PerMinute(GetUserOrAddress(context), passwordLimit));
        });
    }

    private static RateLimitPartition<string> PerMinute(string key, int limit)
    {
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = limit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    }

    private static string GetUserOrAddress(HttpContext context)
    {
        return context.User.TryGetUserId(out var userId) ? $"user:{userId}" : GetAddress(context);
    }

    private static string GetAddress(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;
        if (address?.IsIPv4MappedToIPv6 == true)
            address = address.MapToIPv4();

        return address?.ToString() ?? "unknown";
    }

    private static int ReadLimit(IConfigurationSection settings, string name, int defaultValue)
    {
        var limit = settings.GetValue(name, defaultValue);
        if (limit <= 0)
            throw new InvalidOperationException($"Значение RateLimiting:{name} должно быть больше нуля.");

        return limit;
    }

    private static void ConfigureTrustedProxies(IServiceCollection services, IConfigurationSection settings)
    {
        var proxies = settings.GetSection("KnownProxies").Get<string[]>() ?? [];
        if (proxies.Length == 0)
            return;

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardedForHeaderName = "X-Real-IP";
            options.ForwardLimit = 1;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
            foreach (var proxy in proxies)
            {
                if (!IPAddress.TryParse(proxy, out var address))
                    throw new InvalidOperationException("В RateLimiting:KnownProxies укажите IP-адреса прокси.");

                options.KnownProxies.Add(address);
            }
        });
    }
}
