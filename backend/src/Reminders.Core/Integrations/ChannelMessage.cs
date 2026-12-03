namespace Reminders.Core.Integrations;

public sealed class ChannelMessage
{
    public string Text { get; }

    public ChannelMessage(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Text = text;
    }
}
