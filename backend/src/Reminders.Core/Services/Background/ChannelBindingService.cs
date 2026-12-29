using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class ChannelBindingService
{
    private const string ChatTaken = "Этот чат уже подключён к другой команде. Создайте новую ссылку и выберите другой чат.";
    private const string ChatUnavailable = "Исходный чат больше не подключён. Обновите список чатов и повторите попытку.";

    private readonly IChannelRepository channelRepository;
    private readonly TimeProvider timeProvider;

    public ChannelBindingService(
        IChannelRepository channelRepository,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(channelRepository);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.channelRepository = channelRepository;
        this.timeProvider = timeProvider;
    }

    public async Task<bool> TryBindAsync(
        ChannelBindingRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(request.Code)
            || string.IsNullOrWhiteSpace(request.Address)
            || string.IsNullOrWhiteSpace(request.Title))
        {
            return false;
        }

        var codeHash = SecretTokens.Hash(request.Code);
        var binding = await channelRepository.FindBindingForUpdateAsync(
            codeHash, cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (binding is null
            || binding.Type != request.Type
            || binding.UsedAt is not null
            || binding.CancelledAt is not null
            || binding.FailureReason is not null
            || utcNow < binding.CreatedAt
            || utcNow >= binding.ExpiresAt)
        {
            return false;
        }

        var bound = binding.Kind switch
        {
            ChannelBindingKind.Connect => await TryConnectAsync(binding, request, utcNow, cancellationToken),
            ChannelBindingKind.Replace => await TryReplaceAsync(binding, request, utcNow, cancellationToken),
            ChannelBindingKind.Reconnect => await TryReconnectAsync(binding, request, cancellationToken),
            _ => false
        };

        if (bound)
            binding.UsedAt = utcNow;

        return bound;
    }

    private async Task<bool> TryConnectAsync(
        ChannelBinding binding, ChannelBindingRequest request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var targets = await channelRepository.ListTargetsAsync(binding.TeamId, cancellationToken);
        if (targets.Any(target => target.Type == request.Type))
            return Fail(binding, "У команды уже есть подключённый чат. Выберите замену чата.");

        if (await channelRepository.TargetExistsAsync(request.Type, request.Address, cancellationToken))
            return Fail(binding, ChatTaken);

        AddTarget(binding.TeamId, request, utcNow);
        return true;
    }

    private async Task<bool> TryReplaceAsync(
        ChannelBinding binding, ChannelBindingRequest request, DateTime utcNow, CancellationToken cancellationToken)
    {
        var current = await FindCurrentTargetAsync(binding, cancellationToken);
        if (current is null)
            return Fail(binding, ChatUnavailable);

        if (current.Address == request.Address)
            return Fail(binding, "Этот чат уже подключён. Создайте новую ссылку и выберите другой чат.");

        if (await channelRepository.TargetExistsAsync(request.Type, request.Address, cancellationToken))
            return Fail(binding, ChatTaken);

        if (!await channelRepository.DetachTargetAsync(binding.TeamId, current.Id, utcNow, cancellationToken))
            return Fail(binding, ChatUnavailable);

        AddTarget(binding.TeamId, request, utcNow);
        return true;
    }

    private async Task<bool> TryReconnectAsync(
        ChannelBinding binding, ChannelBindingRequest request, CancellationToken cancellationToken)
    {
        var current = await FindCurrentTargetAsync(binding, cancellationToken);
        if (current is null)
            return Fail(binding, ChatUnavailable);

        if (current.Address != request.Address)
            return Fail(binding, "Выбран другой чат. Создайте новую ссылку и выберите исходный чат.");

        current.Title = request.Title;
        current.ChatLink = request.ChatLink;
        current.BrokenReason = null;
        return true;
    }

    private static bool Fail(ChannelBinding binding, string reason)
    {
        binding.FailureReason = reason;
        return false;
    }

    private async Task<ChannelTarget?> FindCurrentTargetAsync(ChannelBinding binding, CancellationToken cancellationToken)
    {
        if (binding.TargetId is not Guid targetId)
            return null;

        var target = await channelRepository.FindTargetAsync(binding.TeamId, targetId, cancellationToken);
        return target?.Type == binding.Type ? target : null;
    }

    private void AddTarget(Guid teamId, ChannelBindingRequest request, DateTime utcNow)
    {
        channelRepository.AddTarget(new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = teamId,
            Type = request.Type,
            Address = request.Address,
            Title = request.Title,
            ChatLink = request.ChatLink,
            CreatedAt = utcNow
        });
    }
}
