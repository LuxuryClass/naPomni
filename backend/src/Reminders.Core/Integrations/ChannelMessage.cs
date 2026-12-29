namespace Reminders.Core.Integrations;

public sealed class ChannelMessage
{
    public string Title { get; }
    public DateTimeOffset ScheduledAt { get; }
    public Uri? ReminderUri { get; }
    // UTC может быть выбран явно. Флаг указывает, что определить пояс напоминания не удалось.
    public bool IsFallbackTime { get; }

    public ChannelMessage(
        string title,
        DateTimeOffset scheduledAt,
        Uri? reminderUri = null,
        bool isFallbackTime = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        if (reminderUri is { IsAbsoluteUri: false })
            throw new ArgumentException("Ссылка должна быть абсолютной.", nameof(reminderUri));

        Title = title;
        ScheduledAt = scheduledAt;
        ReminderUri = reminderUri;
        IsFallbackTime = isFallbackTime;
    }
}
