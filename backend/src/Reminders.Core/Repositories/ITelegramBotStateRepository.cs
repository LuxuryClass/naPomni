using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public interface ITelegramBotStateRepository
{
    Task<ITelegramReaderLease?> TryAcquireReaderAsync(CancellationToken cancellationToken);
    Task<TelegramBotState> GetOrCreateAsync(CancellationToken cancellationToken);
}

public interface ITelegramReaderLease : IAsyncDisposable
{
    CancellationToken LockLostToken { get; }
}
