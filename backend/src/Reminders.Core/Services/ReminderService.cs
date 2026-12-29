using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;
using Reminders.Core.Validation;

namespace Reminders.Core.Services;

public sealed class ReminderService
{
    private readonly IReminderRepository reminderRepository;
    private readonly TeamAccess teamAccess;
    private readonly ITransactionalUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<ReminderService> logger;

    public ReminderService(
        IReminderRepository reminderRepository,
        TeamAccess teamAccess,
        ITransactionalUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ILogger<ReminderService> logger)
    {
        ArgumentNullException.ThrowIfNull(reminderRepository);
        ArgumentNullException.ThrowIfNull(teamAccess);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);

        this.reminderRepository = reminderRepository;
        this.teamAccess = teamAccess;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    public async Task<IReadOnlyList<ReminderResponse>> ListAsync(Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var reminders = await reminderRepository.ListDetailsByTeamIdAsync(userId, teamId, cancellationToken);
        return reminders.Select(ToResponse).ToArray();
    }

    public Task<IReadOnlyList<ReminderOccurrenceResponse>> ListAllAsync(
        Guid userId,
        DateOnly occurrenceDate,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        return ListOccurrencesAsync(userId, null, occurrenceDate, occurrenceDate, utcNow, false, cancellationToken);
    }

    public Task<IReadOnlyList<ReminderOccurrenceResponse>> ListCalendarAsync(
        Guid userId,
        Guid? teamId,
        int year,
        int month,
        CancellationToken cancellationToken)
    {
        if (year is < 1 or > 9999 || month is < 1 or > 12)
            throw new ValidationException("Укажите год от 1 до 9999 и месяц от 1 до 12.");

        var fromDate = new DateOnly(year, month, 1);
        var toDate = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        return ListOccurrencesAsync(userId, teamId, fromDate, toDate, utcNow, false, cancellationToken);
    }

    public Task<IReadOnlyList<ReminderOccurrenceResponse>> ListArchiveAsync(
        Guid userId,
        Guid? teamId,
        CancellationToken cancellationToken)
    {
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var utcToday = DateOnly.FromDateTime(utcNow);
        var earliestToday = utcToday == DateOnly.MinValue ? utcToday : utcToday.AddDays(-1);
        var fromDate = GetArchiveStart(earliestToday);
        return ListOccurrencesAsync(userId, teamId, fromDate, utcToday, utcNow, true, cancellationToken);
    }

    private static DateOnly GetArchiveStart(DateOnly today)
    {
        var startOfMonth = new DateOnly(today.Year, today.Month, 1);
        return startOfMonth == DateOnly.MinValue ? startOfMonth : startOfMonth.AddMonths(-1);
    }

    private async Task<IReadOnlyList<ReminderOccurrenceResponse>> ListOccurrencesAsync(
        Guid userId,
        Guid? teamId,
        DateOnly fromDate,
        DateOnly toDate,
        DateTime utcNow,
        bool archive,
        CancellationToken cancellationToken)
    {
        if (teamId is Guid id)
            await teamAccess.RequireMembershipAsync(userId, id, cancellationToken);

        var candidates = await reminderRepository.ListCandidatesForRangeAsync(
            userId, teamId, fromDate, toDate, cancellationToken);
        var occurrences = new List<ReminderOccurrenceResponse>();

        foreach (var details in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var firstDay = fromDate.DayNumber;
            foreach (var version in details.ScheduleVersions)
            {
                var lastDay = Math.Min(version.ValidUntilExclusive.DayNumber - 1, toDate.DayNumber);
                AddOccurrences(details, GetSchedule(details, version), firstDay, lastDay, utcNow, archive, occurrences);
                firstDay = lastDay + 1;
                if (firstDay > toDate.DayNumber)
                    break;
            }

            if (firstDay <= toDate.DayNumber)
                AddOccurrences(details, details.Reminder, firstDay, toDate.DayNumber, utcNow, archive, occurrences);
        }

        var ordered = archive
            ? occurrences.OrderByDescending(item => item.OccurrenceDate).ThenByDescending(item => item.ScheduledAt)
            : occurrences.OrderBy(item => item.OccurrenceDate).ThenBy(item => item.ScheduledAt);
        return ordered.ThenBy(item => item.ReminderId).ToArray();
    }

    private void AddOccurrences(
        ReminderDetails details,
        Reminder schedule,
        int firstDay,
        int lastDay,
        DateTime utcNow,
        bool archive,
        List<ReminderOccurrenceResponse> occurrences)
    {
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(schedule.TimeZoneId, out var zone))
        {
            logger.LogWarning(
                "Напоминание {ReminderId} пропущено. Часовой пояс {TimeZoneId} недоступен.",
                details.Reminder.Id, schedule.TimeZoneId);
            return;
        }

        var localToday = GetLocalDate(utcNow, zone);
        if (archive)
        {
            firstDay = Math.Max(firstDay, GetArchiveStart(localToday).DayNumber);
            lastDay = Math.Min(lastDay, localToday.DayNumber - 1);
        }

        var startDay = DateOnly.FromDateTime(schedule.StartLocal).DayNumber;
        firstDay = Math.Max(firstDay, startDay);
        if (schedule.RepeatUnit is null)
            lastDay = Math.Min(lastDay, startDay);

        for (var day = firstDay; day <= lastDay; day++)
        {
            var date = DateOnly.FromDayNumber(day);
            if (GetScheduledAt(schedule, date, zone) is not DateTime scheduledAt)
                continue;

            var completion = details.Completions.FirstOrDefault(item => item.OccurrenceDate == date);
            var completedAt = completion?.ReopenedAt is null ? completion?.CompletedAt : null;
            occurrences.Add(ToOccurrenceResponse(details, schedule, date, scheduledAt, completedAt, localToday));
        }
    }

    public async Task<ReminderResponse> GetAsync(Guid userId, Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        await teamAccess.RequireMembershipAsync(userId, teamId, cancellationToken);

        var details = await FindDetailsAsync(userId, teamId, reminderId, cancellationToken);
        return ToResponse(details);
    }

    public async Task<ReminderResponse> CreateAsync(
        Guid userId,
        Guid teamId,
        ReminderCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);
        RequestValidator.Validate(request);

        var reminder = CreateDraft(
            request.Title, request.Description, request.StartLocal, request.TimeZoneId,
            request.RepeatUnit, request.RepeatEvery
        );

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        SetNextOccurrence(reminder, utcNow, isUpdate: false);

        reminder.Id = Guid.NewGuid();
        reminder.TeamId = teamId;
        reminder.AuthorId = userId;
        reminder.CreatedAt = utcNow;

        reminderRepository.Add(reminder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var details = await FindDetailsAsync(userId, teamId, reminder.Id, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(details);
    }

    public async Task<ReminderResponse> UpdateAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        ReminderUpdateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);
        RequestValidator.Validate(request);

        var reminder = await LockReminderAsync(teamId, reminderId, request.Version, cancellationToken);

        var draft = CreateDraft(
            request.Title, request.Description, request.StartLocal, request.TimeZoneId,
            request.RepeatUnit, request.RepeatEvery
        );

        if (reminder.StartLocal != draft.StartLocal
            || reminder.TimeZoneId != draft.TimeZoneId
            || reminder.RepeatUnit != draft.RepeatUnit
            || reminder.RepeatEvery != draft.RepeatEvery)
        {
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;
            await RescheduleAsync(reminder, draft, utcNow, cancellationToken);

            reminder.StartLocal = draft.StartLocal;
            reminder.TimeZoneId = draft.TimeZoneId;
            reminder.RepeatUnit = draft.RepeatUnit;
            reminder.RepeatEvery = draft.RepeatEvery;
            reminder.NextOccurrenceNumber = draft.NextOccurrenceNumber;
            reminder.NextFireAt = draft.NextFireAt;
        }

        reminder.Title = draft.Title;
        reminder.Description = draft.Description;

        await SaveChangesAsync(reminder, cancellationToken);
        var details = await FindDetailsAsync(userId, teamId, reminderId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return ToResponse(details);
    }

    public Task<ReminderOccurrenceResponse> CompleteAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        return SetCompletionAsync(userId, teamId, reminderId, request, completed: true, cancellationToken);
    }

    public Task<ReminderOccurrenceResponse> ReopenAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        ReminderCompletionRequest request,
        CancellationToken cancellationToken)
    {
        return SetCompletionAsync(userId, teamId, reminderId, request, completed: false, cancellationToken);
    }

    public async Task DeleteAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);

        var reminder = await FindReminderAsync(teamId, reminderId, cancellationToken);
        reminderRepository.Remove(reminder);
        await SaveChangesAsync(reminder, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<ReminderOccurrenceResponse> SetCompletionAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        ReminderCompletionRequest request,
        bool completed,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        RequestValidator.Validate(request);
        var date = request.OccurrenceDate!.Value;

        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        await teamAccess.RequireMembershipForUpdateAsync(userId, teamId, cancellationToken);

        await LockReminderAsync(teamId, reminderId, request.Version, cancellationToken);
        var details = await reminderRepository.FindDetailsForDateAsync(teamId, reminderId, date, cancellationToken)
            ?? throw new NotFoundException("Напоминание не найдено.");
        var reminder = GetSchedule(details, details.ScheduleVersions.FirstOrDefault());
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(reminder.TimeZoneId, out var zone))
            throw new ValidationException("Часовой пояс напоминания недоступен. Выберите другой часовой пояс.");

        var scheduledAt = GetScheduledAt(reminder, date, zone)
            ?? throw new ValidationException("На выбранную дату напоминание не запланировано.");
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        var localToday = GetLocalDate(utcNow, zone);
        if (!completed && date < localToday)
            throw new ValidationException("Нельзя вернуть в работу напоминание за прошедший день.");

        var completion = await reminderRepository.FindCompletionAsync(teamId, reminderId, date, cancellationToken);
        if (completed && completion is not { ReopenedAt: null })
        {
            completion = MarkCompleted(completion, reminderId, date, userId, utcNow);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        else if (!completed && completion is { ReopenedAt: null })
        {
            if (utcNow < scheduledAt)
                reminderRepository.RemoveCompletion(completion);
            else
                completion.ReopenedAt = utcNow;

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        var completedAt = completed ? completion?.CompletedAt : null;
        return ToOccurrenceResponse(details, reminder, date, scheduledAt, completedAt, localToday);
    }

    private static Reminder GetSchedule(ReminderDetails details, ReminderScheduleVersion? version)
    {
        if (version is null)
            return details.Reminder;

        return new Reminder
        {
            StartLocal = version.StartLocal,
            TimeZoneId = version.TimeZoneId,
            RepeatUnit = version.RepeatUnit,
            RepeatEvery = version.RepeatEvery
        };
    }

    private async Task RescheduleAsync(
        Reminder reminder,
        Reminder draft,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        TimeZoneInfo.TryFindSystemTimeZoneById(reminder.TimeZoneId, out var oldZone);
        var today = GetLocalDate(utcNow, oldZone ?? TimeZoneInfo.FindSystemTimeZoneById(draft.TimeZoneId));
        var boundary = await reminderRepository.GetLastScheduleBoundaryAsync(reminder.Id, cancellationToken);
        var changesSeries = reminder.RepeatUnit.HasValue || draft.RepeatUnit.HasValue;
        var saveVersion = changesSeries
            && (boundary is null || today > boundary)
            && (DateOnly.FromDateTime(reminder.StartLocal) < today
                || (draft.RepeatUnit.HasValue && DateOnly.FromDateTime(draft.StartLocal) < today));
        if (saveVersion)
            boundary = today;

        if (draft.RepeatUnit is null && DateOnly.FromDateTime(draft.StartLocal) < boundary)
            throw new ValidationException("Нельзя перенести разовое напоминание на архивную дату серии.");

        SetNextOccurrence(draft, utcNow, isUpdate: true, activeFrom: boundary);
        var fromDate = boundary ?? DateOnly.FromDateTime(reminder.StartLocal);
        await ResetChangedCompletionsAsync(reminder, draft, oldZone, fromDate, cancellationToken);

        if (saveVersion)
        {
            reminderRepository.AddScheduleVersion(new ReminderScheduleVersion
            {
                ReminderId = reminder.Id,
                ValidUntilExclusive = today,
                StartLocal = reminder.StartLocal,
                TimeZoneId = reminder.TimeZoneId,
                RepeatUnit = reminder.RepeatUnit,
                RepeatEvery = reminder.RepeatEvery
            });
        }
    }

    private async Task ResetChangedCompletionsAsync(
        Reminder reminder,
        Reminder draft,
        TimeZoneInfo? oldZone,
        DateOnly fromDate,
        CancellationToken cancellationToken)
    {
        var newZone = TimeZoneInfo.FindSystemTimeZoneById(draft.TimeZoneId);
        var completions = await reminderRepository.ListCompletionsForRescheduleAsync(
            reminder.Id, fromDate, cancellationToken);

        foreach (var completion in completions)
        {
            var date = completion.OccurrenceDate;
            if (oldZone is not null
                && GetScheduledAt(reminder, date, oldZone) is DateTime previous
                && GetScheduledAt(draft, date, newZone) == previous)
                continue;

            reminderRepository.RemoveCompletion(completion);
        }
    }

    private ReminderCompletion MarkCompleted(
        ReminderCompletion? completion,
        Guid reminderId,
        DateOnly date,
        Guid userId,
        DateTime utcNow)
    {
        if (completion is null)
        {
            completion = new ReminderCompletion { ReminderId = reminderId, OccurrenceDate = date };
            reminderRepository.AddCompletion(completion);
        }

        completion.CompletedById = userId;
        completion.CompletedAt = utcNow;
        completion.ReopenedAt = null;
        return completion;
    }

    private async Task<Reminder> LockReminderAsync(
        Guid teamId,
        Guid reminderId,
        uint? version,
        CancellationToken cancellationToken)
    {
        var reminder = await reminderRepository.FindByIdForUpdateAsync(teamId, reminderId, cancellationToken)
            ?? throw new NotFoundException("Напоминание не найдено.");
        if (reminder.Version != version)
            throw CreateVersionConflict();

        return reminder;
    }

    private async Task<ReminderDetails> FindDetailsAsync(
        Guid userId,
        Guid teamId,
        Guid reminderId,
        CancellationToken cancellationToken)
    {
        return await reminderRepository.FindDetailsAsync(userId, teamId, reminderId, cancellationToken)
            ?? throw new NotFoundException("Напоминание не найдено.");
    }

    private async Task<Reminder> FindReminderAsync(Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        return await reminderRepository.FindByIdAsync(teamId, reminderId, cancellationToken)
            ?? throw new NotFoundException("Напоминание не найдено.");
    }

    private async Task SaveChangesAsync(Reminder reminder, CancellationToken cancellationToken)
    {
        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
            when (exception.Entries.Any(entry => ReferenceEquals(entry.Entity, reminder)))
        {
            throw CreateVersionConflict(exception);
        }
    }

    private static Reminder CreateDraft(
        string title,
        string? description,
        DateTime? startLocal,
        string timeZoneId,
        RepeatUnit? repeatUnit,
        int? repeatEvery)
    {
        if (title.Any(character => char.IsControl(character) || character is '\u2028' or '\u2029'))
            throw new ValidationException("Укажите название напоминания в одну строку без управляющих символов.");

        if (startLocal is not DateTime start || start.Kind != DateTimeKind.Unspecified)
            throw new ValidationException("Укажите дату и время без UTC и смещения, а часовой пояс передайте отдельно.");

        var normalizedStart = start.AddTicks(-(start.Ticks % TimeSpan.TicksPerMicrosecond));
        if (normalizedStart == DateTime.MinValue || start == DateTime.MaxValue)
            throw new ValidationException("Дата начала выходит за допустимый диапазон.");

        var normalizedTimeZoneId = timeZoneId.Trim();
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(normalizedTimeZoneId, out _))
            throw new ValidationException("Указан неизвестный часовой пояс.");

        if (repeatUnit is null && repeatEvery is not null)
            throw new ValidationException("Для разового напоминания интервал повтора должен быть пустым.");

        if (repeatUnit is not null && repeatEvery is not > 0)
            throw new ValidationException("Для периодического напоминания укажите положительный интервал повтора.");

        return new Reminder
        {
            Title = title.Trim(),
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            StartLocal = normalizedStart,
            TimeZoneId = normalizedTimeZoneId,
            RepeatUnit = repeatUnit,
            RepeatEvery = repeatEvery
        };
    }

    private static DateOnly GetLocalDate(DateTime utcNow, TimeZoneInfo zone)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone));
    }

    private static DateTime? GetScheduledAt(Reminder reminder, DateOnly date, TimeZoneInfo zone)
    {
        var start = DateOnly.FromDateTime(reminder.StartLocal);
        if (date < start)
            return null;

        var days = date.DayNumber - start.DayNumber;
        var years = date.Year - start.Year;
        var intervals = reminder.RepeatUnit switch
        {
            null => days,
            RepeatUnit.Day => days,
            RepeatUnit.Week => days / 7,
            RepeatUnit.Month => years * 12 + date.Month - start.Month,
            RepeatUnit.Year => years,
            _ => throw new ValidationException("Неизвестная единица повтора.")
        };

        var number = intervals / (reminder.RepeatEvery ?? 1);
        var scheduledAt = ScheduleCalculator.GetOccurrenceUtc(reminder, number);
        if (scheduledAt is null)
            return null;

        var local = TimeZoneInfo.ConvertTimeFromUtc(scheduledAt.Value, zone);
        return DateOnly.FromDateTime(local) == date ? scheduledAt : null;
    }

    private static void SetNextOccurrence(
        Reminder reminder,
        DateTime utcNow,
        bool isUpdate,
        DateOnly? activeFrom = null)
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(reminder.TimeZoneId);
        bool IsUpcoming(DateTime occurrence)
        {
            return occurrence > utcNow && (activeFrom is null || GetLocalDate(occurrence, zone) >= activeFrom);
        }

        var firstFireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, 0);
        if (firstFireAt is null || firstFireAt == DateTime.MinValue || firstFireAt == DateTime.MaxValue)
            throw new ValidationException("Дата начала выходит за допустимый диапазон.");

        if (reminder.RepeatUnit is not null)
        {
            var firstRepeatAt = ScheduleCalculator.GetOccurrenceUtc(reminder, 1);
            if (firstRepeatAt is null || firstRepeatAt == DateTime.MaxValue)
                throw new ValidationException("При таком интервале невозможно рассчитать первое повторение.");
        }

        if (IsUpcoming(firstFireAt.Value))
        {
            reminder.NextOccurrenceNumber = 0;
            reminder.NextFireAt = firstFireAt;
            return;
        }

        if (!isUpdate)
            throw new ValidationException("Время напоминания уже прошло.");

        if (reminder.RepeatUnit is null)
        {
            reminder.NextOccurrenceNumber = 1;
            reminder.NextFireAt = null;
            return;
        }

        var firstPossible = 1;
        var lastPossible = int.MaxValue;
        while (firstPossible < lastPossible)
        {
            var number = firstPossible + (lastPossible - firstPossible) / 2;
            var fireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, number);
            if (fireAt is DateTime occurrence && !IsUpcoming(occurrence))
                firstPossible = number + 1;
            else
                lastPossible = number;
        }

        var nextFireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, firstPossible);
        if (nextFireAt is null || nextFireAt == DateTime.MaxValue)
            throw new ValidationException("У расписания нет следующего срабатывания в допустимом диапазоне.");

        reminder.NextOccurrenceNumber = firstPossible;
        reminder.NextFireAt = nextFireAt;
    }

    private static ConflictException CreateVersionConflict(Exception? innerException = null)
    {
        return new ConflictException(
            ErrorCodes.ReminderVersionConflict,
            "Напоминание уже изменилось или было удалено. Обновите список и повторите действие.",
            innerException
        );
    }

    private static ReminderOccurrenceResponse ToOccurrenceResponse(
        ReminderDetails details,
        Reminder schedule,
        DateOnly date,
        DateTime scheduledAt,
        DateTime? completedAt,
        DateOnly localToday)
    {
        var status = date < localToday ? ReminderStatus.Overdue : ReminderStatus.Pending;
        var response = new ReminderOccurrenceResponse
        {
            OccurrenceDate = date,
            ScheduledAt = scheduledAt,
            Status = completedAt.HasValue ? ReminderStatus.Completed : status,
            CompletedAt = completedAt
        };
        var delivery = details.Deliveries.FirstOrDefault(item => item.ScheduledAt == scheduledAt);
        FillResponse(response, details, schedule, delivery);
        return response;
    }

    private static ReminderResponse ToResponse(ReminderDetails details)
    {
        var response = new ReminderResponse();
        FillResponse(response, details, details.Reminder, details.LastDelivery);
        return response;
    }

    private static void FillResponse(
        ReminderResponse response,
        ReminderDetails details,
        Reminder schedule,
        Delivery? delivery)
    {
        var reminder = details.Reminder;
        response.ReminderId = reminder.Id;
        response.TeamId = reminder.TeamId;
        response.AuthorId = reminder.AuthorId;
        response.AuthorFirstName = details.AuthorFirstName;
        response.AuthorLastName = details.AuthorLastName;
        response.AuthorEmail = details.AuthorEmail;
        response.Title = reminder.Title;
        response.Description = reminder.Description;
        response.StartLocal = schedule.StartLocal;
        response.TimeZoneId = schedule.TimeZoneId;
        response.RepeatUnit = schedule.RepeatUnit;
        response.RepeatEvery = schedule.RepeatEvery;
        response.NextFireAt = schedule.NextFireAt;
        response.CreatedAt = reminder.CreatedAt;
        response.Version = reminder.Version;

        if (delivery is null)
            return;

        response.LastDelivery = new LastDeliveryResponse
        {
            DeliveryId = delivery.Id,
            ChannelTargetId = delivery.TargetId,
            Status = delivery.Status,
            ScheduledAt = delivery.ScheduledAt,
            DeliveredAt = delivery.DeliveredAt,
            LastError = delivery.LastError
        };
    }
}
