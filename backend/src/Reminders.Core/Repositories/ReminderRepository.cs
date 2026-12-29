using System.Data;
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
            .AsTracking()
            .SingleOrDefaultAsync(cancellationToken);
    }

    public Task<ReminderDetails?> FindDetailsAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        CancellationToken cancellationToken)
    {
        var reminders = VisibleReminders(userId, teamId).Where(reminder => reminder.Id == reminderId);
        return QueryDetails(reminders).SingleOrDefaultAsync(cancellationToken);
    }

    public Task<ReminderDetails?> FindDetailsForDateAsync(
        Guid teamId,
        Guid reminderId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        var reminders = dbContext.Reminders.Where(reminder => reminder.TeamId == teamId && reminder.Id == reminderId);
        return QueryOccurrenceDetails(reminders, occurrenceDate, occurrenceDate).SingleOrDefaultAsync(cancellationToken);
    }

    public Task<DateOnly?> GetLastScheduleBoundaryAsync(Guid reminderId, CancellationToken cancellationToken)
    {
        return dbContext.ReminderScheduleVersions
            .Where(version => version.ReminderId == reminderId)
            .MaxAsync(version => (DateOnly?)version.ValidUntilExclusive, cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderDetails>> ListDetailsByTeamIdAsync(
        Guid userId,
        Guid teamId,
        CancellationToken cancellationToken)
    {
        var reminders = VisibleReminders(userId, teamId);
        return await QueryDetails(reminders).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderDetails>> ListCandidatesForRangeAsync(
        Guid userId,
        Guid? teamId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var start = fromDate.ToDateTime(TimeOnly.MinValue);
        var end = toDate.ToDateTime(TimeOnly.MaxValue);

        var reminders = VisibleReminders(userId, teamId)
            .Where(reminder => (reminder.StartLocal <= end
                    && (reminder.StartLocal >= start || reminder.RepeatUnit != null))
                || dbContext.ReminderScheduleVersions.Any(version => version.ReminderId == reminder.Id
                    && fromDate < version.ValidUntilExclusive
                    && version.StartLocal <= end));

        var query = QueryOccurrenceDetails(reminders, fromDate, toDate);
        if (dbContext.Database.CurrentTransaction is not null)
            return await query.AsSingleQuery().ToListAsync(cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var candidates = await query.ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return candidates;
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

    public async Task<IReadOnlyList<ReminderCompletion>> ListCompletionsAsync(
        IReadOnlyCollection<(Guid ReminderId, DateOnly OccurrenceDate)> occurrences,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(occurrences);
        cancellationToken.ThrowIfCancellationRequested();
        if (occurrences.Count == 0)
            return [];

        var keys = occurrences.Distinct().ToArray();
        var reminderIds = keys.Select(key => key.ReminderId).ToArray();
        var dates = keys.Select(key => key.OccurrenceDate).ToArray();

        return await dbContext.ReminderCompletions
            .FromSql($"""
                SELECT c.*
                FROM reminder_completions AS c
                JOIN unnest({reminderIds}, {dates}) AS requested(reminder_id, occurrence_date)
                    ON c.reminder_id = requested.reminder_id
                    AND c.occurrence_date = requested.occurrence_date
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ReminderCompletion>> ListCompletionsForRescheduleAsync(
        Guid reminderId,
        DateOnly fromDate,
        CancellationToken cancellationToken)
    {
        return await dbContext.ReminderCompletions
            .AsTracking()
            .Where(completion => completion.ReminderId == reminderId
                && completion.OccurrenceDate >= fromDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reminder>> ListByTeamIdAsync(Guid teamId, CancellationToken cancellationToken)
    {
        return await dbContext.Reminders
            .Where(reminder => reminder.TeamId == teamId)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reminder>> ListDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken)
    {
        ValidateDueQuery(utcNow, batchSize);

        return await dbContext.Reminders
            .AsTracking()
            .Where(reminder => reminder.NextFireAt != null && reminder.NextFireAt <= utcNow)
            .OrderBy(reminder => reminder.NextFireAt)
            .ThenBy(reminder => reminder.Id)
            .Take(batchSize)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Reminder>> ListDueForUpdateAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken)
    {
        ValidateDueQuery(utcNow, batchSize);
        if (dbContext.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Для блокировки напоминаний нужна активная транзакция.");

        return await dbContext.Reminders
            .FromSql($"""
                SELECT r.*, r.xmin
                FROM reminders AS r
                WHERE r.next_fire_at <= {utcNow}
                ORDER BY r.next_fire_at, r.id
                LIMIT {batchSize}
                FOR UPDATE OF r SKIP LOCKED
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);
    }

    public void Add(Reminder reminder)
    {
        dbContext.Reminders.Add(reminder);
    }

    public void AddScheduleVersion(ReminderScheduleVersion version)
    {
        dbContext.ReminderScheduleVersions.Add(version);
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

    private static void ValidateDueQuery(DateTime utcNow, int batchSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(batchSize);

        if (utcNow.Kind != DateTimeKind.Utc)
            throw new ArgumentException("Время должно быть задано в UTC.", nameof(utcNow));
    }

    private IQueryable<Reminder> VisibleReminders(Guid userId, Guid? teamId)
    {
        return dbContext.Reminders
            .Where(reminder => teamId == null || reminder.TeamId == teamId)
            .Where(reminder => dbContext.TeamMembers.Any(member => member.TeamId == reminder.TeamId
                && member.UserId == userId
                && member.User.DeactivatedAt == null));
    }

    private IQueryable<ReminderDetails> QueryOccurrenceDetails(
        IQueryable<Reminder> reminders,
        DateOnly fromDate,
        DateOnly toDate)
    {
        var firstUtcDate = fromDate == DateOnly.MinValue ? fromDate : fromDate.AddDays(-1);
        var lastUtcDate = toDate == DateOnly.MaxValue ? toDate : toDate.AddDays(1);
        var fromUtc = firstUtcDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toUtc = lastUtcDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        var days = toDate.DayNumber - fromDate.DayNumber + 1;

        return from reminder in reminders.AsNoTracking().AsSplitQuery()
               join author in dbContext.Users on reminder.AuthorId equals author.Id
               select new ReminderDetails
               {
                   Reminder = reminder,
                   AuthorEmail = author.Email,
                   AuthorFirstName = author.FirstName,
                   AuthorLastName = author.LastName,
                   ScheduleVersions = dbContext.ReminderScheduleVersions
                       .Where(version => version.ReminderId == reminder.Id
                           && version.ValidUntilExclusive > fromDate)
                       .OrderBy(version => version.ValidUntilExclusive)
                       .Take(days)
                       .ToList(),
                   Completions = dbContext.ReminderCompletions
                       .Where(completion => completion.ReminderId == reminder.Id
                           && completion.OccurrenceDate >= fromDate
                           && completion.OccurrenceDate <= toDate)
                       .ToList(),
                   Deliveries = dbContext.Deliveries
                       .Where(delivery => delivery.TeamId == reminder.TeamId
                           && delivery.ReminderId == reminder.Id
                           && delivery.ScheduledAt >= fromUtc
                           && delivery.ScheduledAt <= toUtc)
                       .OrderByDescending(delivery => delivery.CreatedAt)
                       .ThenByDescending(delivery => delivery.Id)
                       .ToList()
               };
    }

    private IQueryable<ReminderDetails> QueryDetails(IQueryable<Reminder> reminders)
    {
        return from reminder in reminders.AsNoTracking()
               join author in dbContext.Users on reminder.AuthorId equals author.Id
               select new ReminderDetails
               {
                   Reminder = reminder,
                   AuthorEmail = author.Email,
                   AuthorFirstName = author.FirstName,
                   AuthorLastName = author.LastName,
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
