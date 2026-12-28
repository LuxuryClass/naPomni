using Reminders.Core.Services.Background;

namespace Reminders.Worker.Jobs;

public sealed class TelegramReceiverJob : PeriodicJob
{
    private readonly IServiceScopeFactory scopeFactory;

    public TelegramReceiverJob(
        TimeSpan pollInterval,
        TimeProvider timeProvider,
        ILogger<TelegramReceiverJob> logger,
        IServiceScopeFactory scopeFactory)
        : base(pollInterval, timeProvider, logger)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        this.scopeFactory = scopeFactory;
    }

    protected override async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var receiver = scope.ServiceProvider.GetRequiredService<TelegramReceiverService>();

        await receiver.ReceiveAsync(cancellationToken);
    }
}
