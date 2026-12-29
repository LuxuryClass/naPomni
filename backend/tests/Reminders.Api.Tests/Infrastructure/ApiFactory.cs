using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc.Testing.Handlers;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Api.Controllers;
using Reminders.Core.Database;
using Telegram.Bot;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Testcontainers.PostgreSql;

namespace Reminders.Api.Tests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestUserIdHeader = "X-Test-User-Id";
    private const string CsrfHeader = "X-CSRF-Token";

    private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:18-alpine")
        .WithDatabase("napomni_api_tests")
        .Build();

    public FakeTimeProvider Clock { get; } = new(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        await container.StartAsync(cancellationToken);

        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }

    public HttpClient CreateClientWithCsrf()
    {
        return CreateDefaultClient(new CsrfTokenHandler(), new CookieContainerHandler());
    }

    public HttpClient CreateAuthenticatedClient(Guid userId)
    {
        var client = CreateClientWithCsrf();
        client.DefaultRequestHeaders.Add(TestUserIdHeader, userId.ToString("D"));
        return client;
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        // AddCore читает настройки при запуске Program, до подмены сервисов.
        builder.ConfigureHostConfiguration(configuration => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["databaseUrl"] = container.GetConnectionString(),
                ["DataProtection:CertificateBase64"] = string.Empty
            }));

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddDataProtection().AddKeyManagementOptions(options =>
                options.XmlRepository = new TestKeyRepository());

            services.RemoveAll<ITelegramBotClient>();
            var telegram = Substitute.For<ITelegramBotClient>();
            telegram.SendRequest(Arg.Any<GetMeRequest>(), Arg.Any<CancellationToken>()).Returns(new User
            {
                Id = 123456,
                IsBot = true,
                FirstName = "Тестовый бот",
                Username = "napomni_test_bot",
                CanJoinGroups = true
            });
            services.AddSingleton(telegram);

            services.AddSingleton<IStartupFilter, TestUserStartupFilter>();
        });
    }

    public override async ValueTask DisposeAsync()
    {
        try
        {
            await base.DisposeAsync();
        }
        finally
        {
            await container.DisposeAsync();
        }
    }

    private sealed class CsrfTokenHandler : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Method == HttpMethod.Post || request.Method == HttpMethod.Put
                || request.Method == HttpMethod.Patch || request.Method == HttpMethod.Delete)
            {
                using var tokenRequest = new HttpRequestMessage(
                    HttpMethod.Get, new Uri(request.RequestUri!, "/api/auth/csrf"));
                if (request.Headers.TryGetValues(TestUserIdHeader, out var userIds))
                    tokenRequest.Headers.Add(TestUserIdHeader, userIds);

                // Оба запроса проходят через один CookieContainerHandler.
                using var tokenResponse = await base.SendAsync(tokenRequest, cancellationToken);
                tokenResponse.EnsureSuccessStatusCode();
                var csrf = Assert.IsType<CsrfTokenResponse>(await tokenResponse.Content
                    .ReadFromJsonAsync<CsrfTokenResponse>(cancellationToken));
                Assert.False(string.IsNullOrWhiteSpace(csrf.Token));
                request.Headers.Remove(CsrfHeader);
                request.Headers.Add(CsrfHeader, csrf.Token);
            }

            return await base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class TestUserStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            return app =>
            {
                // Заголовок обрабатывается только в тестовом хосте.
                app.Use(async (context, nextMiddleware) =>
                {
                    var values = context.Request.Headers[TestUserIdHeader];
                    if (values.Count == 1 && Guid.TryParse(values[0], out var userId) && userId != Guid.Empty)
                    {
                        context.User = new ClaimsPrincipal(new ClaimsIdentity(
                            [new Claim(ClaimTypes.NameIdentifier, userId.ToString("D"))],
                            "Test"));
                    }

                    await nextMiddleware(context);
                });

                next(app);
            };
        }
    }

    private sealed class TestKeyRepository : IXmlRepository
    {
        private readonly ConcurrentQueue<XElement> elements = new();

        public IReadOnlyCollection<XElement> GetAllElements()
        {
            return elements.Select(element => new XElement(element)).ToArray();
        }

        public void StoreElement(XElement element, string friendlyName)
        {
            elements.Enqueue(new XElement(element));
        }
    }
}
