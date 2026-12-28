using Microsoft.EntityFrameworkCore;
using Npgsql;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;
using ChannelBinding = Reminders.Core.Models.ChannelBinding;

namespace Reminders.Core.Services;

public sealed class ChannelService
{
    private const int BindingLifetimeHours = 1;
    private const string DeliveryTargetForeignKey = "fk_deliveries_channel_targets_team_id_target_id";
    private const string ChannelNotFoundMessage = "Чат команды не найден.";

    private readonly IChannelRepository channelRepository;
    private readonly TeamAccess teamAccess;
    private readonly IChannelConnector channelConnector;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;

    public ChannelService(
        IChannelRepository channelRepository,
        TeamAccess teamAccess,
        IChannelConnector channelConnector,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(teamAccess);
        ArgumentNullException.ThrowIfNull(channelConnector);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.channelRepository = channelRepository;
        this.teamAccess = teamAccess;
        this.channelConnector = channelConnector;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
    }

    public async Task<ChannelBindingResponse> CreateBindingAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        var code = SecretTokens.Generate();
        var link = await channelConnector.CreateBindingLinkAsync(code, cancellationToken);

        // Пока Telegram отвечал, администратор мог потерять права.
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireAdministratorForUpdateAsync(userId, teamId, cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var binding = new ChannelBinding
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Type = channelConnector.Type,
            CodeHash = SecretTokens.Hash(code),
            CreatedAt = utcNow,
            ExpiresAt = utcNow.AddHours(BindingLifetimeHours)
        };

        channelRepository.AddBinding(binding);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ChannelBindingResponse
        {
            Link = link.AbsoluteUri,
            ExpiresAt = binding.ExpiresAt
        };
    }

    public async Task<IReadOnlyList<ChannelTargetResponse>> ListAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var targets = await channelRepository.ListTargetsAsync(teamId, cancellationToken);
        return targets.Select(ToResponse).ToArray();
    }

    public async Task RemoveAsync(Guid userId, Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireAdministratorForUpdateAsync(userId, teamId, cancellationToken);

        var target = await channelRepository.FindTargetAsync(teamId, targetId, cancellationToken)
            ?? throw new NotFoundException(ChannelNotFoundMessage);

        channelRepository.RemoveTarget(target);
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Count == 1
                && ReferenceEquals(exception.Entries[0].Entity, target))
        {
            exception.Entries[0].State = EntityState.Detached;
            throw new NotFoundException(ChannelNotFoundMessage);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
                { SqlState: PostgresErrorCodes.ForeignKeyViolation, ConstraintName: DeliveryTargetForeignKey })
        {
            foreach (var entry in exception.Entries.Where(entry => ReferenceEquals(entry.Entity, target)))
                entry.State = EntityState.Unchanged;

            throw new ConflictException(
                ErrorCodes.ChannelHasDeliveries,
                "Этот чат нельзя отвязать, пока с ним связаны записи об отправках.",
                exception
            );
        }

        await transaction.CommitAsync(cancellationToken);
    }

    private static ChannelTargetResponse ToResponse(ChannelTarget target)
    {
        return new ChannelTargetResponse
        {
            ChannelTargetId = target.Id,
            Type = target.Type,
            Title = target.Title,
            ErrorMessage = target.BrokenReason
        };
    }
}
