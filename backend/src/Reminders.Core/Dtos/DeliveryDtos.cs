using Reminders.Core.Utils;

namespace Reminders.Core.Dtos;

public class DeliveryResponse
{
    public Guid DeliveryId { get; set; }
    public Guid TeamId { get; set; }
    public Guid? ReminderId { get; set; }
    public Guid ChannelTargetId { get; set; }
    public string? ChannelTitle { get; set; }
    public string Title { get; set; } = null!;
    public DateTime ScheduledAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DeliveryStatus Status { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
