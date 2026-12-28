using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Services.Background;
using Reminders.Worker.Tests.Infrastructure;

namespace Reminders.Worker.Tests.TelegramReceiverTests;

public class ParallelReceiversTests : IClassFixture<PostgresFixture>
{
    private readonly PostgresFixture fixture;
    private readonly TelegramReceiverScenario scenario;

    public ParallelReceiversTests(PostgresFixture fixture)
    {
        this.fixture = fixture;
        scenario = new TelegramReceiverScenario(fixture);
    }

    [Fact]
    public async Task OnlyOneWorkerPollsAndNextWorkerContinuesFromCommittedOffset()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        var lastUpdateAt = scenario.UtcNow.AddMinutes(-1);
        await scenario.SeedAsync(token, 100, lastUpdateAt, scenario.Request);

        var reading = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var response = new TaskCompletionSource<IReadOnlyList<ChannelUpdate>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        scenario.Reader.ReadAsync(100, Arg.Any<CancellationToken>()).Returns(
            call =>
            {
                reading.TrySetResult();
                return response.Task.WaitAsync(call.Arg<CancellationToken>());
            },
            _ => Task.FromResult<IReadOnlyList<ChannelUpdate>>([]));
        scenario.ReturnUpdates(101);

        using var secondHost = scenario.CreateBuilder().Build();
        var firstPass = scenario.ReceiveAsync(token);
        try
        {
            await reading.Task.WaitAsync(token);
            await using var scope = secondHost.Services.CreateAsyncScope();
            var competitor = scope.ServiceProvider.GetRequiredService<TelegramReceiverService>();
            await competitor.ReceiveAsync(token);

            await scenario.Reader.Received(1).ReadAsync(Arg.Any<long?>(), Arg.Any<CancellationToken>());
            await scenario.AssertStateAsync(100, lastUpdateAt, token);
        }
        finally
        {
            response.TrySetResult([new ChannelUpdate(100, scenario.Request)]);
            await firstPass;
        }

        await using var nextScope = secondHost.Services.CreateAsyncScope();
        var nextReceiver = nextScope.ServiceProvider.GetRequiredService<TelegramReceiverService>();
        await nextReceiver.ReceiveAsync(token);

        await scenario.Reader.Received(1).ReadAsync(101, Arg.Any<CancellationToken>());
        await scenario.AssertBindingAsync(scenario.Request, scenario.UtcNow, token);
        await scenario.AssertStateAsync(101, scenario.UtcNow, token);
    }

    [Fact]
    public async Task LateResponseAfterSessionLossCannotOverwriteNewReadersBindingOrOffset()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        var token = timeout.Token;
        var staleRequest = scenario.Request with { Address = "-999", Code = "stale-code" };
        await scenario.SeedAsync(token, 100, scenario.UtcNow.AddMinutes(-1), staleRequest, scenario.Request);

        using var host = scenario.CreateBuilder().Build();
        await using var scope = host.Services.CreateAsyncScope();
        var receiver = scope.ServiceProvider.GetRequiredService<TelegramReceiverService>();
        var context = scope.ServiceProvider.GetRequiredService<RemindersDbContext>();
        var reading = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var lateResponse = new TaskCompletionSource<IReadOnlyList<ChannelUpdate>>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        scenario.Reader.ReadAsync(100, Arg.Any<CancellationToken>()).Returns(
            call =>
            {
                reading.TrySetResult(call.Arg<CancellationToken>());
                // Имитируем ответ Telegram, который уже в пути и не успел отмениться.
                return lateResponse.Task.WaitAsync(token);
            },
            _ => Task.FromResult<IReadOnlyList<ChannelUpdate>>([new ChannelUpdate(200, scenario.Request)]));

        var newReaderTime = scenario.UtcNow;
        var firstPass = Record.ExceptionAsync(() => receiver.ReceiveAsync(token));
        Exception? firstError;
        try
        {
            var readToken = await reading.Task.WaitAsync(token);
            Assert.False(readToken.IsCancellationRequested);
            var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = readToken.Register(() => cancelled.TrySetResult());

            await TelegramReceiverScenario.TerminateSessionAsync(fixture, context, token);
            // Сигнал потери блокировки передаётся связанному токену асинхронно.
            await cancelled.Task.WaitAsync(token);
            token.ThrowIfCancellationRequested();

            await scenario.ReceiveAsync(token);
            await scenario.AssertStateAsync(201, newReaderTime, token);
            scenario.Clock.Advance(TimeSpan.FromMinutes(1));
        }
        finally
        {
            lateResponse.TrySetResult([new ChannelUpdate(149, staleRequest)]);
            firstError = await firstPass;
        }

        Assert.IsAssignableFrom<OperationCanceledException>(firstError);
        await scenario.AssertBindingAsync(staleRequest, null, token);
        await scenario.AssertBindingAsync(scenario.Request, newReaderTime, token);
        await scenario.AssertStateAsync(201, newReaderTime, token);
    }
}
