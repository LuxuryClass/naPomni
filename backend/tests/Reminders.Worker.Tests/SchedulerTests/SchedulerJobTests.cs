using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Reminders.Core.Services.Background;
using Reminders.Worker.Jobs;

namespace Reminders.Worker.Tests.SchedulerTests;

public class SchedulerJobTests
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task CreatesAndDisposesASchedulerScopeForEachPass()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var timeProvider = new ObservableTimeProvider();
        var firstScheduler = new ControlledScheduler();
        var secondScheduler = new ControlledScheduler();
        var schedulers = new Queue<ControlledScheduler>([firstScheduler, secondScheduler]);

        await using var services = new ServiceCollection()
            .AddScoped<ISchedulerService>(_ => schedulers.Dequeue())
            .BuildServiceProvider(validateScopes: true);

        using var job = new SchedulerJob(
            Interval,
            timeProvider,
            NullLogger<SchedulerJob>.Instance,
            services.GetRequiredService<IServiceScopeFactory>()
        );

        await job.StartAsync(cancellationToken);
        try
        {
            await firstScheduler.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(firstScheduler.Disposed.IsCompleted);
            Assert.False(secondScheduler.Started.IsCompleted);

            firstScheduler.Complete();
            await firstScheduler.Disposed.WaitAsync(TestTimeout, cancellationToken);

            await timeProvider.DelayStarted.WaitAsync(TestTimeout, cancellationToken);
            timeProvider.Advance(Interval);

            await secondScheduler.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(secondScheduler.Disposed.IsCompleted);

            secondScheduler.Complete();
            await secondScheduler.Disposed.WaitAsync(TestTimeout, cancellationToken);

            Assert.Equal(1, firstScheduler.CallCount);
            Assert.Equal(1, secondScheduler.CallCount);
        }
        finally
        {
            await job.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
        }
    }

    [Fact]
    public async Task StopAsyncCancelsTheSchedulerAndDisposesItsScope()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var scheduler = new ControlledScheduler();

        await using var services = new ServiceCollection()
            .AddScoped<ISchedulerService>(_ => scheduler)
            .BuildServiceProvider(validateScopes: true);

        using var job = new SchedulerJob(
            Interval,
            new FakeTimeProvider(),
            NullLogger<SchedulerJob>.Instance,
            services.GetRequiredService<IServiceScopeFactory>()
        );

        await job.StartAsync(cancellationToken);
        CancellationToken schedulerToken;
        try
        {
            schedulerToken = await scheduler.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(schedulerToken.IsCancellationRequested);
            Assert.False(scheduler.Disposed.IsCompleted);
        }
        finally
        {
            await job.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
        }

        Assert.True(schedulerToken.IsCancellationRequested);
        Assert.True(scheduler.Disposed.IsCompletedSuccessfully);
        Assert.Equal(1, scheduler.CallCount);
    }

    private sealed class ControlledScheduler : ISchedulerService, IAsyncDisposable
    {
        private readonly TaskCompletionSource<CancellationToken> started =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource disposed =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int callCount;

        public Task<CancellationToken> Started => started.Task;
        public Task Disposed => disposed.Task;
        public int CallCount => Volatile.Read(ref callCount);

        public Task ScheduleDueAsync(CancellationToken cancellation)
        {
            Interlocked.Increment(ref callCount);
            started.TrySetResult(cancellation);
            return completion.Task.WaitAsync(cancellation);
        }

        public void Complete() => completion.SetResult();

        public ValueTask DisposeAsync()
        {
            disposed.TrySetResult();
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ObservableTimeProvider : FakeTimeProvider
    {
        private readonly TaskCompletionSource delayStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task DelayStarted => delayStarted.Task;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            delayStarted.TrySetResult();
            return timer;
        }
    }
}
