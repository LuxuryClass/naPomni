using Reminders.Core.Models;

namespace Reminders.Core.Repositories;

public interface IReminderRepository
{
    Task<Reminder?> FindByIdAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken);

    Task<Reminder?> FindByIdForUpdateAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken);

    Task<ReminderDetails?> FindDetailsAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        CancellationToken cancellationToken);

    Task<ReminderDetails?> FindDetailsForDateAsync(
        Guid teamId,
        Guid reminderId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken);

    Task<DateOnly?> GetLastScheduleBoundaryAsync(Guid reminderId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReminderDetails>> ListDetailsByTeamIdAsync(
        Guid userId,
        Guid teamId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ReminderDetails>> ListCandidatesForRangeAsync(
        Guid userId,
        Guid? teamId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken);

    Task<ReminderCompletion?> FindCompletionAsync(
        Guid teamId,
        Guid reminderId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ReminderCompletion>> ListCompletionsAsync(
        IReadOnlyCollection<(Guid ReminderId, DateOnly OccurrenceDate)> occurrences,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ReminderCompletion>> ListCompletionsForRescheduleAsync(
        Guid reminderId,
        DateOnly fromDate,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<Reminder>> ListByTeamIdAsync(Guid teamId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Reminder>> ListDueAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken);

    Task<IReadOnlyList<Reminder>> ListDueForUpdateAsync(DateTime utcNow, int batchSize,CancellationToken cancellationToken);

    void Add(Reminder reminder);

    void AddScheduleVersion(ReminderScheduleVersion version);

    void Remove(Reminder reminder);

    void AddCompletion(ReminderCompletion completion);

    void RemoveCompletion(ReminderCompletion completion);
}
