namespace Reminders.Core.Integrations;

public interface IChannelSender
{
    Task<SendResult> SendAsync(
        string address,
        ChannelMessage message,
        CancellationToken cancellationToken);
}
