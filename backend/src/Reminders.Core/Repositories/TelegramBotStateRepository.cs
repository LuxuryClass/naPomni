using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

internal sealed class TelegramBotStateRepository : ITelegramBotStateRepository
{
    private const int BotStateId = 1;
    private const long ReaderLockKey = 0x4C6F636B4B6579L;

    private readonly RemindersDbContext dbContext;
    private readonly PostgresSessionLock sessionLock;
    private PostgresSessionLease? activeLease;

    public TelegramBotStateRepository(
        RemindersDbContext dbContext,
        PostgresSessionLock sessionLock)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        ArgumentNullException.ThrowIfNull(sessionLock);

        this.dbContext = dbContext;
        this.sessionLock = sessionLock;
    }

    public async Task<TelegramBotState> GetOrCreateAsync(CancellationToken cancellationToken)
    {
        if (activeLease is null || !activeLease.IsActive)
            throw new InvalidOperationException("Сначала захвати право чтения Telegram.");

        var state = await dbContext.TelegramBotStates.FindAsync(BotStateId, cancellationToken);
        if (state is not null)
            return state;

        state = new TelegramBotState { Id = BotStateId };
        dbContext.TelegramBotStates.Add(state);

        return state;
    }

    public async Task<ISessionLease?> TryAcquireReaderAsync(CancellationToken cancellationToken)
    {
        activeLease = await sessionLock.TryAcquireAsync(ReaderLockKey, cancellationToken);
        return activeLease;
    }
}
