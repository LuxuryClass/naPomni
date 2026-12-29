using System.Collections.Concurrent;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Utils;
using Telegram.Bot;
using Testcontainers.PostgreSql;

namespace Reminders.Api.Tests.Infrastructure;

public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private const string TestUserIdHeader = "X-Test-User-Id";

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

    public HttpClient CreateAuthenticatedClient(Guid userId)
    {
        var client = CreateClient();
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
            services.AddSingleton(Substitute.For<ITelegramBotClient>());
            services.RemoveAll<IChannelConnector>();
            services.AddSingleton<IChannelConnector, TestTelegramConnector>();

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

    private sealed class TestTelegramConnector : IChannelConnector
    {
        public ChannelType Type => ChannelType.Telegram;

        public Task<Uri> CreateBindingLinkAsync(string code, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(new Uri($"https://t.me/napomni_test_bot?startgroup={Uri.EscapeDataString(code)}"));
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
