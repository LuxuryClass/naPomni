using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class ChannelService
{
    private const int BindingLifetimeHours = 1;
    private const string ChannelNotFoundMessage = "Чат команды не найден.";
    private const string BindingNotFoundMessage = "Попытка подключения чата не найдена.";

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

    public Task<ChannelBindingResponse> CreateBindingAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return StartBindingAsync(userId, teamId, null, ChannelBindingKind.Connect, cancellationToken);
    }

    public Task<ChannelBindingResponse> CreateReplacementAsync(
        Guid userId,
        Guid teamId,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        return StartBindingAsync(userId, teamId, targetId, ChannelBindingKind.Replace, cancellationToken);
    }

    public Task<ChannelBindingResponse> CreateReconnectionAsync(
        Guid userId,
        Guid teamId,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        return StartBindingAsync(userId, teamId, targetId, ChannelBindingKind.Reconnect, cancellationToken);
    }

    public async Task<ChannelBindingStatusResponse?> GetBindingStatusAsync(
        Guid userId,
        Guid teamId,
        Guid? bindingId,
        CancellationToken cancellationToken)
    {
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);
        var binding = await channelRepository.FindBindingForAdministratorAsync(
            userId, teamId, channelConnector.Type, bindingId, cancellationToken);

        if (binding is null)
        {
            if (bindingId.HasValue)
                throw new NotFoundException(BindingNotFoundMessage);

            return null;
        }

        return new ChannelBindingStatusResponse
        {
            BindingId = binding.Id,
            Kind = binding.Kind,
            TargetId = binding.TargetId,
            Status = GetStatus(binding, timeProvider.GetUtcNow().UtcDateTime),
            ExpiresAt = binding.ExpiresAt,
            ErrorMessage = binding.FailureReason
        };
    }

    public async Task CancelBindingAsync(Guid userId, Guid teamId, Guid bindingId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireAdministratorForUpdateAsync(userId, teamId, cancellationToken);
        var binding = await channelRepository.FindBindingForAdministratorAsync(
            userId, teamId, channelConnector.Type, bindingId, cancellationToken)
            ?? throw new NotFoundException(BindingNotFoundMessage);

        var cancelled = await channelRepository.CancelPendingBindingsAsync(
            teamId, binding.Type, bindingId, timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
        if (cancelled == 0 && binding.CancelledAt is null)
            throw new ConflictException(ErrorCodes.ChannelBindingConflict, "Попытка подключения уже завершена.");

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<ChannelBindingResponse> StartBindingAsync(
        Guid userId,
        Guid teamId,
        Guid? targetId,
        ChannelBindingKind kind,
        CancellationToken cancellationToken)
    {
        await teamAccess.RequireAdministratorAsync(userId, teamId, cancellationToken);

        var code = SecretTokens.Generate();
        var link = await channelConnector.CreateBindingLinkAsync(code, cancellationToken);

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireAdministratorForUpdateAsync(userId, teamId, cancellationToken);

        var targets = await channelRepository.ListTargetsAsync(teamId, cancellationToken);
        var current = targets.SingleOrDefault(target => target.Type == channelConnector.Type);
        if (kind == ChannelBindingKind.Connect && current is not null)
            throw new ConflictException(ErrorCodes.ChannelAlreadyConnected, "Чат уже подключён. Выберите замену чата.");

        if (targetId.HasValue && current?.Id != targetId)
            throw new NotFoundException(ChannelNotFoundMessage);

        if (kind == ChannelBindingKind.Reconnect && current?.BrokenReason is null)
            throw new ConflictException(ErrorCodes.ChannelBindingConflict, "Чат уже доступен.");

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        utcNow = utcNow.AddTicks(-(utcNow.Ticks % TimeSpan.TicksPerMicrosecond));
        await channelRepository.CancelPendingBindingsAsync(teamId, channelConnector.Type, null, utcNow, cancellationToken);

        var binding = new ChannelBinding
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Type = channelConnector.Type,
            Kind = kind,
            TargetId = targetId,
            CodeHash = SecretTokens.Hash(code),
            CreatedAt = utcNow,
            ExpiresAt = utcNow.AddHours(BindingLifetimeHours)
        };

        channelRepository.AddBinding(binding);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ChannelBindingResponse
        {
            BindingId = binding.Id,
            Kind = binding.Kind,
            Link = link.AbsoluteUri,
            ExpiresAt = binding.ExpiresAt
        };
    }

    public async Task<IReadOnlyList<ChannelTargetResponse>> ListAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var targets = await channelRepository.ListTargetsForMemberAsync(userId, teamId, cancellationToken);
        return targets.Select(ToResponse).ToArray();
    }

    public async Task RemoveAsync(Guid userId, Guid teamId, Guid targetId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireAdministratorForUpdateAsync(userId, teamId, cancellationToken);

        var target = await channelRepository.FindTargetAsync(teamId, targetId, cancellationToken)
            ?? throw new NotFoundException(ChannelNotFoundMessage);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (!await channelRepository.DetachTargetAsync(teamId, targetId, utcNow, cancellationToken))
            throw new NotFoundException(ChannelNotFoundMessage);

        await channelRepository.CancelPendingBindingsAsync(teamId, target.Type, null, utcNow, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private static ChannelBindingStatus GetStatus(ChannelBinding binding, DateTime utcNow)
    {
        if (binding.UsedAt.HasValue)
            return ChannelBindingStatus.Completed;

        if (binding.CancelledAt.HasValue)
            return ChannelBindingStatus.Cancelled;

        if (binding.FailureReason is not null)
            return ChannelBindingStatus.Failed;

        return binding.ExpiresAt <= utcNow ? ChannelBindingStatus.Expired : ChannelBindingStatus.Pending;
    }

    private static ChannelTargetResponse ToResponse(ChannelTarget target)
    {
        return new ChannelTargetResponse
        {
            ChannelTargetId = target.Id,
            Type = target.Type,
            Title = target.Title,
            ChatLink = target.ChatLink,
            ErrorMessage = target.BrokenReason
        };
    }
}
