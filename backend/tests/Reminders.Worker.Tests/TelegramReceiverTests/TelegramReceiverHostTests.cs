using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Reminders.Core.Config;
using Reminders.Core.Integrations;
using Reminders.Core.Repositories;
using Reminders.Worker.Jobs;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

public class TelegramReceiverHostTests : IClassFixture<PostgresFixture>
{
    private readonly TelegramReceiverScenario scenario;

    public TelegramReceiverHostTests(PostgresFixture fixture)
    {
        scenario = new TelegramReceiverScenario(fixture);
    }

    [Fact]
    public async Task HostBindsChatThenCancelsNextReadAndReleasesLeaseOnShutdown()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var cancellationToken = timeout.Token;
        await scenario.SeedAsync(cancellationToken, 100, scenario.UtcNow.AddMinutes(-1), scenario.Request);

        var secondRead = new TaskCompletionSource<(long? Offset, CancellationToken Token)>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var pendingResponse = new TaskCompletionSource<IReadOnlyList<ChannelUpdate>>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        // Первый проход привязывает чат. Второй ждёт Telegram до остановки хоста.
        scenario.Reader.ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>()).Returns(
            _ => Task.FromResult<IReadOnlyList<ChannelUpdate>>([new ChannelUpdate(100, scenario.Request)]),
            call =>
            {
                var token = call.Arg<CancellationToken>();
                secondRead.TrySetResult((call.ArgAt<long?>(0), token));
                return pendingResponse.Task.WaitAsync(TimeSpan.FromSeconds(30), token);
            });

        using var host = CreateReceiverHost();
        await host.StartAsync(cancellationToken);
        CancellationToken readToken;
        try
        {
            var read = await secondRead.Task.WaitAsync(cancellationToken);
            readToken = read.Token;
            Assert.False(readToken.IsCancellationRequested);
            Assert.Equal(101L, read.Offset);

            await using var scope = host.Services.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
            await using var competingLease = await repository.TryAcquireReaderAsync(cancellationToken);
            Assert.Null(competingLease);
        }
        finally
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await host.StopAsync(stopTimeout.Token);
            stopTimeout.Token.ThrowIfCancellationRequested();
        }

        Assert.True(readToken.IsCancellationRequested);
        await using var nextScope = host.Services.CreateAsyncScope();
        var nextRepository = nextScope.ServiceProvider.GetRequiredService<ITelegramBotStateRepository>();
        await using var nextLease = await nextRepository.TryAcquireReaderAsync(cancellationToken);
        Assert.NotNull(nextLease);

        await scenario.AssertStateAsync(101, scenario.UtcNow, cancellationToken);
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, cancellationToken);
    }

    private IHost CreateReceiverHost()
    {
        var builder = scenario.CreateBuilder();
        builder.Configuration["TelegramReceiver:PollInterval"] = "00:00:00.010";
        builder.Services.AddHostedService<TelegramReceiverJob>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<TelegramReceiverOptions>>().Value;

            return new TelegramReceiverJob(
                options.PollInterval,
                // Часы сервисов фиксированы, а таймер задачи должен запустить второй проход.
                TimeProvider.System,
                provider.GetRequiredService<ILogger<TelegramReceiverJob>>(),
                provider.GetRequiredService<IServiceScopeFactory>()
            );
        });

        return builder.Build();
    }
}
