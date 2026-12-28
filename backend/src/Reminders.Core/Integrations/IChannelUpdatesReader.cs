using Reminders.Core.Utils;

namespace Reminders.Core.Integrations;

public interface IChannelUpdatesReader
{
    Task<IReadOnlyList<ChannelUpdate>> ReadAsync(
        long? offset, CancellationToken cancellationToken);
}

public sealed record ChannelUpdate(
    long Id, 
    ChannelBindingRequest? Binding);

public sealed record ChannelBindingRequest(
    ChannelType Type,
    string Address,
    string Title,
    string Code,
    string? ChatLink = null);
