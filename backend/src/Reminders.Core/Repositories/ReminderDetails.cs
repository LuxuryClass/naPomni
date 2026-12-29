using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public sealed class ReminderDetails
{
    public required Reminder Reminder { get; init; }
    public IReadOnlyList<ReminderScheduleVersion> ScheduleVersions { get; init; } = [];
    public required string AuthorEmail { get; init; }
    public string? AuthorFirstName { get; init; }
    public string? AuthorLastName { get; init; }
    public IReadOnlyList<ReminderCompletion> Completions { get; init; } = [];
    public IReadOnlyList<Delivery> Deliveries { get; init; } = [];
    public Delivery? LastDelivery { get; init; }
}
