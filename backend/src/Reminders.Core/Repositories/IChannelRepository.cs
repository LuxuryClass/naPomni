using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Repositories;

public interface IChannelRepository
{
    Task<ChannelBinding?> FindBindingByCodeHashAsync(string codeHash, CancellationToken cancellationToken);

    Task<ChannelBinding?> FindBindingForUpdateAsync(string codeHash, CancellationToken cancellationToken);

    Task<ChannelBinding?> FindBindingAsync(Guid teamId, Guid bindingId, CancellationToken cancellationToken);

    Task<ChannelBinding?> FindLatestBindingAsync(Guid teamId, ChannelType type, CancellationToken cancellationToken);

    Task<int> CancelPendingBindingsAsync(
        Guid teamId,
        ChannelType type,
        Guid? bindingId,
        DateTime utcNow,
        CancellationToken cancellationToken);

    Task<ChannelTarget?> FindTargetAsync(Guid teamId, Guid targetId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ChannelTarget>> ListTargetsAsync(Guid teamId, CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<Guid, string>> GetTargetTitlesAsync(
        Guid teamId,
        Guid[] targetIds,
        CancellationToken cancellationToken);

    Task<bool> DetachTargetAsync(Guid teamId, Guid targetId, DateTime utcNow, CancellationToken cancellationToken);

    Task<bool> TargetExistsAsync(ChannelType type, string address, CancellationToken cancellationToken);

    void AddBinding(ChannelBinding binding);

    void AddTarget(ChannelTarget target);
}
