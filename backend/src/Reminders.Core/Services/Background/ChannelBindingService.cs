using Reminders.Core.Integrations;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;

namespace Reminders.Core.Services;

public sealed class ChannelBindingService
{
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
        var binding = await channelRepository.FindBindingByCodeHashAsync(
            codeHash, cancellationToken);

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        if (binding is null
            || binding.Type != request.Type
            || binding.UsedAt is not null
            || utcNow < binding.CreatedAt
            || utcNow >= binding.ExpiresAt)
        {
            return false;
        }

        if (await channelRepository.TargetExistsAsync(
            request.Type, request.Address, cancellationToken))
        {
            return false;
        }

        channelRepository.AddTarget(new ChannelTarget
        {
            Id = Guid.NewGuid(),
            TeamId = binding.TeamId,
            Type = request.Type,
            Address = request.Address,
            Title = request.Title,
            CreatedAt = utcNow
        });

        binding.UsedAt = utcNow;
        return true;
    }
}
