using Reminders.Core.Utils;

namespace Reminders.Core.Integrations;

public interface IChannelConnector
{
    ChannelType Type { get; }
    Task<Uri> CreateBindingLinkAsync(string code, CancellationToken cancellationToken);
}
