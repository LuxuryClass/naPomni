using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public sealed class ReminderDetails
{
    public required Reminder Reminder { get; init; }
    public required string AuthorEmail { get; init; }
    public string? AuthorDisplayName { get; init; }
    public ReminderCompletion? Completion { get; init; }
    public Delivery? LastDelivery { get; init; }
}
