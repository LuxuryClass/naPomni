namespace Reminders.Core.Config;

public sealed class DispatcherOptions
{
    public const string SectionName = "Dispatcher";

    public int MaxParallelSends { get; set; } = 4;
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan LeaseDuration { get; set; } = TimeSpan.FromMinutes(2);
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromSeconds(20);
}
