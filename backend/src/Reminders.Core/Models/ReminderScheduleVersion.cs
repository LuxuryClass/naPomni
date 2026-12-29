using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;
using Reminders.Core.Utils;

namespace Reminders.Core.Models;

[PrimaryKey(nameof(ReminderId), nameof(ValidUntilExclusive))]
public sealed class ReminderScheduleVersion
{
    public Guid ReminderId { get; set; }
    public DateOnly ValidUntilExclusive { get; set; }

    [Column(TypeName = "timestamp without time zone")]
    public DateTime StartLocal { get; set; }
    public string TimeZoneId { get; set; } = null!;
    public RepeatUnit? RepeatUnit { get; set; }
    public int? RepeatEvery { get; set; }
}
