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

    public Task<Reminder?> FindByIdForUpdateAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        return dbContext.Reminders
            .FromSql($"""
                SELECT r.*, r.xmin FROM reminders AS r
                WHERE r.team_id = {teamId} AND r.id = {reminderId}
                FOR UPDATE
                """)
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<ReminderDetails?> FindDetailsAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        var reminders = dbContext.Reminders.Where(reminder => reminder.TeamId == teamId && reminder.Id == reminderId);
        return QueryDetails(reminders).SingleOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderDetails>> ListDetailsByTeamIdAsync(
        Guid teamId,
        CancellationToken cancellationToken)
    {
        var reminders = dbContext.Reminders.Where(reminder => reminder.TeamId == teamId);
        return await QueryDetails(reminders).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderDetails>> ListCandidatesForDateAsync(
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        var start = occurrenceDate.ToDateTime(TimeOnly.MinValue);
        var end = occurrenceDate.ToDateTime(TimeOnly.MaxValue);

        var reminders = dbContext.Reminders
            .Where(reminder => dbContext.TeamMembers.Any(member => member.TeamId == reminder.TeamId
                && member.UserId == userId
                && member.User.DeactivatedAt == null))
            .Where(reminder => reminder.StartLocal <= end
                && (reminder.StartLocal >= start || reminder.RepeatUnit != null));

        return await QueryDetails(reminders, occurrenceDate).ToListAsync(cancellationToken);
    }

    public Task<ReminderCompletion?> FindCompletionAsync(
        Guid teamId,
        Guid reminderId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        return dbContext.ReminderCompletions
            .AsTracking()
            .SingleOrDefaultAsync(completion => completion.ReminderId == reminderId
                && completion.OccurrenceDate == occurrenceDate
                && dbContext.Reminders.Any(reminder => reminder.Id == completion.ReminderId
                    && reminder.TeamId == teamId), cancellationToken);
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

    public void AddCompletion(ReminderCompletion completion)
    {
        dbContext.ReminderCompletions.Add(completion);
    }

    public void RemoveCompletion(ReminderCompletion completion)
    {
        dbContext.ReminderCompletions.Remove(completion);
    }

    private IQueryable<ReminderDetails> QueryDetails(IQueryable<Reminder> reminders, DateOnly? occurrenceDate = null)
    {
        return from reminder in reminders.AsNoTracking()
               join author in dbContext.Users on reminder.AuthorId equals author.Id
               select new ReminderDetails
               {
                   Reminder = reminder,
                   AuthorEmail = author.Email,
                   AuthorFirstName = author.FirstName,
                   AuthorLastName = author.LastName,
                   Completion = dbContext.ReminderCompletions
                       .FirstOrDefault(completion => completion.ReminderId == reminder.Id
                           && completion.OccurrenceDate == occurrenceDate),
                   LastDelivery = dbContext.Deliveries
                       .Where(delivery => delivery.TeamId == reminder.TeamId
                           && delivery.ReminderId == reminder.Id)
                       .OrderByDescending(delivery => delivery.ScheduledAt)
                       .ThenByDescending(delivery => delivery.CreatedAt)
                       .ThenByDescending(delivery => delivery.Id)
                       .FirstOrDefault()
               };
    }
}
