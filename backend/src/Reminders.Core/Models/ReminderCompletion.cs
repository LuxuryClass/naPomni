using Microsoft.EntityFrameworkCore;

namespace Reminders.Core.Models;

[PrimaryKey(nameof(ReminderId), nameof(OccurrenceDate))]
public class ReminderCompletion
{
    public Guid ReminderId { get; set; }
    public DateOnly OccurrenceDate { get; set; }
    public DateTime CompletedAt { get; set; }
    public Guid CompletedById { get; set; }
    public DateTime? ReopenedAt { get; set; }
}
