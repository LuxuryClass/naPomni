using Reminders.Core.Database;
using Reminders.Core.Exceptions;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class DeliveryService
{
    private readonly IDeliveryRepository deliveryRepository;
    private readonly IChannelRepository channelRepository;
    private readonly TeamAccess teamAccess;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;

    public DeliveryService(
        IDeliveryRepository deliveryRepository,
        IChannelRepository channelRepository,
        TeamAccess teamAccess,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(deliveryRepository);
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(teamAccess);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.deliveryRepository = deliveryRepository;
        this.channelRepository = channelRepository;
        this.teamAccess = teamAccess;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
    }

    public async Task RetryAsync(Guid userId, Guid teamId, Guid deliveryId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);

        var delivery = await deliveryRepository.FindByIdAsync(teamId, deliveryId, cancellationToken)
            ?? throw new NotFoundException("Отправка не найдена.");

        if (delivery.Status != DeliveryStatus.Failed)
        {
            throw new ConflictException(
                ErrorCodes.DeliveryRetryConflict, "Повторить можно только неудачную отправку.");
        }

        if (await channelRepository.FindTargetAsync(teamId, delivery.TargetId, cancellationToken) is null)
            throw new ConflictException(ErrorCodes.ChannelDetached, "Повтор невозможен. Чат отвязан от команды.");

        var queued = await deliveryRepository.TryRequeueFailedAsync(
            teamId, deliveryId, delivery.Attempts, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        if (!queued)
        {
            throw new ConflictException(
                ErrorCodes.DeliveryRetryConflict, "Состояние отправки изменилось. Обновите карточку напоминания.");
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
