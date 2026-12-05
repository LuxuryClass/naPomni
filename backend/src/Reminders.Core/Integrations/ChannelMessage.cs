namespace Reminders.Core.Integrations;

public sealed class ChannelMessage
{
    public string Text { get; }
    internal (Uri Url, int Offset, int Length)? TextLink { get; }

    public ChannelMessage(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        Text = text;
    }

    internal ChannelMessage(string textBeforeLink, string linkText, Uri link) : this(textBeforeLink + linkText)
    {
        ArgumentNullException.ThrowIfNull(textBeforeLink);
        ArgumentException.ThrowIfNullOrWhiteSpace(linkText);
        ArgumentNullException.ThrowIfNull(link);

        if (!link.IsAbsoluteUri)
            throw new ArgumentException("Ссылка должна быть абсолютной.", nameof(link));

        TextLink = (link, textBeforeLink.Length, linkText.Length);
    }
}
