namespace Reminders.Core.Services.Background;

public interface ISchedulerService
{
    Task ScheduleDueAsync(CancellationToken cancellationToken);
}
