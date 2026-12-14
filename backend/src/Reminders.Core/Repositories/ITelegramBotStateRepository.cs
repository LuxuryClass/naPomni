using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public interface ITelegramBotStateRepository
{
    Task<ISessionLease?> TryAcquireReaderAsync(CancellationToken cancellationToken);
    Task<TelegramBotState> GetOrCreateAsync(CancellationToken cancellationToken);
}
