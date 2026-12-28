using Reminders.Core.Database;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;

namespace Reminders.Core.Services.Background;

public sealed class TelegramReceiverService
{
    private readonly ITelegramBotStateRepository stateRepository;
    private readonly IChannelUpdatesReader updatesReader;
    private readonly ChannelBindingService bindingService;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly TimeSpan offsetExpiration;

    public TelegramReceiverService(
        ITelegramBotStateRepository stateRepository,
        IChannelUpdatesReader updatesReader,
        ChannelBindingService bindingService,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        TimeSpan offsetExpiration)
    {
        ArgumentNullException.ThrowIfNull(stateRepository);
        ArgumentNullException.ThrowIfNull(updatesReader);
        ArgumentNullException.ThrowIfNull(bindingService);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(offsetExpiration, TimeSpan.Zero);

        this.stateRepository = stateRepository;
        this.updatesReader = updatesReader;
        this.bindingService = bindingService;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.offsetExpiration = offsetExpiration;
    }

    public async Task ReceiveAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await using var lease = await stateRepository.TryAcquireReaderAsync(cancellationToken);
        if (lease is null)
            return;

        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, lease.LockLostToken);
        var token = linked.Token;
        token.ThrowIfCancellationRequested();

        var state = await stateRepository.GetOrCreateAsync(token);
        var offset = GetReadOffset(state);
        var updates = await updatesReader.ReadAsync(offset, token);

        token.ThrowIfCancellationRequested();

        foreach (var update in updates.OrderBy(x => x.Id))
        {
            if (offset is long nextId && update.Id < nextId)
                continue;

            var nextOffset = checked(update.Id + 1);
            // Привязка может изменить чат в БД ещё до SaveChangesAsync.
            await using var transaction = update.Binding is null
                ? null
                : await unitOfWork.BeginTransactionAsync(token);

            if (update.Binding is not null)
                await bindingService.TryBindAsync(update.Binding, token);

            token.ThrowIfCancellationRequested();

            state.UpdatesOffset = nextOffset;
            state.LastUpdateAt = timeProvider.GetUtcNow().UtcDateTime;

            await unitOfWork.SaveChangesAsync(token);

            if (transaction is not null)
                await transaction.CommitAsync(token);

            offset = nextOffset;
        }
    }

    private long? GetReadOffset(TelegramBotState state)
    {
        if (state.LastUpdateAt is not DateTime lastUpdateAt)
            return null;

        var elapsed = timeProvider.GetUtcNow().UtcDateTime - lastUpdateAt;
        return elapsed >= offsetExpiration ? null : state.UpdatesOffset;
    }
}
