using Reminders.Core.Utils;

namespace Reminders.Core.Dtos;

public class ChannelBindingResponse
{
    public Guid BindingId { get; set; }
    public ChannelBindingKind Kind { get; set; }
    public string Link { get; set; } = null!;
    public DateTime ExpiresAt { get; set; }
}

public class ChannelBindingStatusResponse
{
    public Guid BindingId { get; set; }
    public ChannelBindingKind Kind { get; set; }
    public Guid? TargetId { get; set; }
    public ChannelBindingStatus Status { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? ErrorMessage { get; set; }
}

public class ChannelTargetResponse
{
    public Guid ChannelTargetId { get; set; }
    public ChannelType Type { get; set; }
    public string Title { get; set; } = null!;
    public string? ChatLink { get; set; }
    public string? ErrorMessage { get; set; }
}
