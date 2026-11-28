using Reminders.Core.Services.Background;

namespace Reminders.Worker.Jobs;

public sealed class SchedulerJob : PeriodicJob
{
    private readonly IServiceScopeFactory scopeFactory;

    public SchedulerJob(
        TimeSpan interval,
        TimeProvider timeProvider,
        ILogger<SchedulerJob> logger,
        IServiceScopeFactory scopeFactory
    ) : base(interval, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        this.scopeFactory = scopeFactory;
    }

    protected override async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<ISchedulerService>();

        await scheduler.ScheduleDueAsync(cancellationToken);
    }
}
