using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public sealed class ReminderRepository : IReminderRepository
{
    private readonly RemindersDbContext dbContext;

    public ReminderRepository(RemindersDbContext dbContext)
    {
        ArgumentNullException.ThrowIfNull(dbContext);
        this.dbContext = dbContext;
    }

    public Task<Reminder?> FindByIdAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        return dbContext.Reminders
            .SingleOrDefaultAsync(
                reminder => reminder.TeamId == teamId && reminder.Id == reminderId,
                cancellationToken
            );
    }

    public async Task<IReadOnlyList<Reminder>> ListByTeamIdAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.Reminders
            .Where(reminder => reminder.TeamId == teamId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reminder>> ListDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(batchSize);

        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Время должно быть задано в UTC.", nameof(utcNow));

        return await dbContext.Reminders
            .AsTracking()
            .Where(reminder => reminder.NextFireAt != null && reminder.NextFireAt <= utcNow)
            .OrderBy(reminder => reminder.NextFireAt)
            .ThenBy(reminder => reminder.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public void Add(Reminder reminder)
    {
        dbContext.Reminders.Add(reminder);
    }

    public void Remove(Reminder reminder)
    {
        dbContext.Reminders.Remove(reminder);
    }
}
