using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;
using Reminders.Api.Auth;

namespace Reminders.Api.Tests;

public class CookieAuthSetupTests
{
    [Theory]
    [InlineData("Production", "__Host-", SameSiteMode.None, SameSiteMode.None, true)]
    [InlineData("Development", "", SameSiteMode.Lax, SameSiteMode.Strict, false)]
    [InlineData("Staging", "__Host-", SameSiteMode.Lax, SameSiteMode.Strict, true)]
    public async Task IssuesAuthAndCsrfCookiesOverInternalHttp(
        string environment, string prefix, SameSiteMode auth, SameSiteMode csrf, bool secure)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddCookieAuth(builder.Environment);
        await using var app = builder.Build();
        app.UseCookiePolicy();
        app.MapGet("/", async (Microsoft.AspNetCore.Http.HttpContext context, IAntiforgery antiforgery) =>
        {
            var tokens = antiforgery.GetAndStoreTokens(context);
            Assert.Equal("X-CSRF-Token", tokens.HeaderName);
            Assert.NotEmpty(tokens.RequestToken!);
            await context.SignInUserAsync(Guid.NewGuid());
        });

        var cancellation = TestContext.Current.CancellationToken;
        await app.StartAsync(cancellation);
        using var client = app.GetTestClient();
        using var response = await client.GetAsync("/", cancellation);
        response.EnsureSuccessStatusCode();
        var cookies = SetCookieHeaderValue.ParseList(response.Headers.GetValues("Set-Cookie").ToList());
        foreach (var (name, sameSite) in new[] { ("auth", auth), ("csrf", csrf) })
        {
            var cookie = Assert.Single(cookies, value => value.Name == prefix + "naPomni." + name);
            Assert.Equal(sameSite, cookie.SameSite);
            Assert.Equal(secure, cookie.Secure);
            Assert.True(cookie.HttpOnly);
            Assert.Equal("/", cookie.Path.Value);
            Assert.False(cookie.Domain.HasValue);
        }
    }
}
