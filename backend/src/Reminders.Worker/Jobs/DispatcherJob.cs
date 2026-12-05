using Reminders.Core.Models;
using Reminders.Core.Services.Background;

namespace Reminders.Worker.Jobs;

public sealed class DispatcherJob : PeriodicJob
{
    private readonly IServiceScopeFactory scopeFactory;
    private readonly int maxParallelSends;

    public DispatcherJob(
        TimeSpan pollInterval,
        TimeProvider timeProvider,
        ILogger<DispatcherJob> logger,
        IServiceScopeFactory scopeFactory,
        int maxParallelSends)
        : base(pollInterval, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxParallelSends);

        this.scopeFactory = scopeFactory;
        this.maxParallelSends = maxParallelSends;
    }

    protected override async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<Delivery> deliveries;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var dispatcher = scope.ServiceProvider.GetRequiredService<DispatcherService>();
            deliveries = await dispatcher.ClaimDueAsync(maxParallelSends, cancellationToken);
        }

        await Task.WhenAll(
            deliveries.Select(delivery => DispatchDeliveryAsync(delivery, cancellationToken)));
    }

    private async Task DispatchDeliveryAsync(Delivery delivery, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var scope = scopeFactory.CreateAsyncScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<DispatcherService>();

        await dispatcher.DispatchAsync(delivery, cancellationToken);
    }
}
