namespace Reminders.Core.Config;

public sealed class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(5);
    public int BatchSize { get; set; } = 100;
}
