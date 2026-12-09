using Reminders.Core.Utils;

namespace Reminders.Core.Integrations;

public sealed class ChannelRegistry
{
    private readonly IReadOnlyDictionary<ChannelType, Func<IChannelSender>> senders;
    private readonly IReadOnlyDictionary<ChannelType, Func<IChannelConnector>> connectors;

    public ChannelRegistry(
        IReadOnlyDictionary<ChannelType, Func<IChannelSender>> senders,
        IReadOnlyDictionary<ChannelType, Func<IChannelConnector>> connectors)
    {
        ArgumentNullException.ThrowIfNull(senders);
        ArgumentNullException.ThrowIfNull(connectors);

        this.senders = senders;
        this.connectors = connectors;
    }

    public IChannelSender GetSender(ChannelType channelType)
    {
        if (!senders.TryGetValue(channelType, out var getSender))
            throw new NotSupportedException($"Для канала {channelType} не зарегистрирован отправитель.");

        return getSender();
    }

    public IChannelConnector GetConnector(ChannelType channelType)
    {
        if (!connectors.TryGetValue(channelType, out var getConnector))
            throw new NotSupportedException($"Для канала {channelType} не зарегистрирован компонент подключения.");

        return getConnector();
    }
}
