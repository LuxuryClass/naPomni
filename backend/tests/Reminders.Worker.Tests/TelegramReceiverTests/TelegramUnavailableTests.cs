using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Reminders.Core.Integrations;
using Reminders.Core.Services.Background;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

public class TelegramUnavailableTests : IClassFixture<PostgresFixture>
{
    private readonly TelegramReceiverScenario scenario;

    public TelegramUnavailableTests(PostgresFixture fixture)
    {
        scenario = new TelegramReceiverScenario(fixture);
    }

    [Fact]
    public async Task FailedReadReleasesLockAndNextWorkerResumesAtSavedOffset()
    {
        var token = TestContext.Current.CancellationToken;
        var lastUpdateAt = scenario.UtcNow.AddMinutes(-1);
        await scenario.SeedAsync(token, 100, lastUpdateAt, scenario.Request);
        var failure = new HttpRequestException("Telegram недоступен.");
        scenario.Reader.ReadAsync(100, Arg.Any<CancellationToken>()).Returns(
            Task.FromException<IReadOnlyList<ChannelUpdate>>(failure),
            Task.FromResult<IReadOnlyList<ChannelUpdate>>([new ChannelUpdate(100, scenario.Request)]));

        using var host = scenario.CreateBuilder().Build();
        await using var scope = host.Services.CreateAsyncScope();
        var receiver = scope.ServiceProvider.GetRequiredService<TelegramReceiverService>();

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => receiver.ReceiveAsync(token));

        Assert.Same(failure, error);
        await scenario.AssertStateAsync(100, lastUpdateAt, token);
        await scenario.AssertBindingAsync(scenario.Request, null, token);

        // Первый scope ещё жив. Блокировку должен освободить сам Receiver при выходе по ошибке.
        await scenario.ReceiveAsync(token);

        await scenario.Reader.Received(2).ReadAsync(100, Arg.Any<CancellationToken>());
        await scenario.AssertStateAsync(101, scenario.UtcNow, token);
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
    }
}
