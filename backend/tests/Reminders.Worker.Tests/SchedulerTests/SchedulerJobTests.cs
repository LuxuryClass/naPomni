using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;
using Reminders.Core.Database;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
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
        var firstPass = new ControlledUnitOfWork();
        var secondPass = new ControlledUnitOfWork();
        await using var services = CreateServices(firstPass, secondPass);

        using var job = new SchedulerJob(
            Interval,
            timeProvider,
            NullLogger<SchedulerJob>.Instance,
            services.GetRequiredService<IServiceScopeFactory>()
        );

        await job.StartAsync(cancellationToken);
        try
        {
            await firstPass.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(firstPass.Disposed.IsCompleted);
            Assert.False(secondPass.Started.IsCompleted);

            firstPass.Complete();
            await firstPass.Disposed.WaitAsync(TestTimeout, cancellationToken);

            await timeProvider.DelayStarted.WaitAsync(TestTimeout, cancellationToken);
            timeProvider.Advance(Interval);

            await secondPass.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(secondPass.Disposed.IsCompleted);

            secondPass.Complete();
            await secondPass.Disposed.WaitAsync(TestTimeout, cancellationToken);

            Assert.Equal(1, firstPass.CallCount);
            Assert.Equal(1, secondPass.CallCount);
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
        var pass = new ControlledUnitOfWork();
        await using var services = CreateServices(pass);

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
            schedulerToken = await pass.Started.WaitAsync(TestTimeout, cancellationToken);
            Assert.False(schedulerToken.IsCancellationRequested);
            Assert.False(pass.Disposed.IsCompleted);
        }
        finally
        {
            await job.StopAsync(cancellationToken).WaitAsync(TestTimeout, cancellationToken);
        }

        Assert.True(schedulerToken.IsCancellationRequested);
        Assert.True(pass.Disposed.IsCompletedSuccessfully);
        Assert.Equal(1, pass.CallCount);
    }

    private static ServiceProvider CreateServices(params ControlledUnitOfWork[] passes)
    {
        var queue = new Queue<ControlledUnitOfWork>(passes);
        var reminders = Substitute.For<IReminderRepository>();
        reminders.ListDueForUpdateAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Reminder>());

        return new ServiceCollection()
            .AddScoped<ITransactionalUnitOfWork>(_ => queue.Dequeue())
            .AddScoped(provider => new SchedulerService(
                reminders,
                Substitute.For<IChannelRepository>(),
                Substitute.For<IDeliveryRepository>(),
                provider.GetRequiredService<ITransactionalUnitOfWork>(),
                TimeProvider.System,
                batchSize: 1))
            .BuildServiceProvider(validateScopes: true);
    }

    private sealed class ControlledUnitOfWork : ITransactionalUnitOfWork, IAsyncDisposable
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

        public async Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellation)
        {
            Interlocked.Increment(ref callCount);
            started.TrySetResult(cancellation);
            await completion.Task.WaitAsync(cancellation);
            return Substitute.For<IDbContextTransaction>();
        }

        public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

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
