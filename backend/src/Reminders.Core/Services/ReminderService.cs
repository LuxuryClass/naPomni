using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Reminders.Core.Database;
using Reminders.Core.Dtos;
using Reminders.Core.Exceptions;
using Reminders.Core.Models;
using Reminders.Core.Repositories;
using Reminders.Core.Utils;
using ValidationException = Reminders.Core.Exceptions.ValidationException;

namespace Reminders.Core.Services;

public sealed class ReminderService
{
    private readonly IReminderRepository reminderRepository;
    private readonly ITeamRepository teamRepository;
    private readonly IUnitOfWork unitOfWork;
    private readonly TimeProvider timeProvider;

    public ReminderService(
        IReminderRepository reminderRepository,
        ITeamRepository teamRepository,
        IUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(reminderRepository);
        ArgumentNullException.ThrowIfNull(teamRepository);
        ArgumentNullException.ThrowIfNull(unitOfWork);
        ArgumentNullException.ThrowIfNull(timeProvider);

        this.reminderRepository = reminderRepository;
        this.teamRepository = teamRepository;
        this.unitOfWork = unitOfWork;
        this.timeProvider = timeProvider;
    }

    public async Task<IReadOnlyList<ReminderResponse>> ListAsync(
        Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        await RequireMembershipAsync(userId, teamId, cancellationToken);

        var reminders = await reminderRepository.ListByTeamIdAsync(teamId, cancellationToken);
        return reminders.Select(ToResponse).ToArray();
    }

    public async Task<ReminderResponse> GetAsync(
        Guid userId, Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        await RequireMembershipAsync(userId, teamId, cancellationToken);

        var reminder = await FindReminderAsync(teamId, reminderId, cancellationToken);
        return ToResponse(reminder);
    }

    public async Task<ReminderResponse> CreateAsync(
        Guid userId, Guid teamId, ReminderCreateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await RequireMembershipAsync(userId, teamId, cancellationToken);
        ValidateRequest(request);

        var reminder = CreateDraft(
            request.Title, request.Description, request.StartLocal, request.TimeZoneId,
            request.RepeatUnit, request.RepeatEvery
        );

        var utcNow = timeProvider.GetUtcNow().UtcDateTime;
        SetNextOccurrence(reminder, utcNow, allowPastRecurringStart: false);

        reminder.Id = Guid.NewGuid();
        reminder.TeamId = teamId;
        reminder.AuthorId = userId;
        reminder.CreatedAt = utcNow;

        reminderRepository.Add(reminder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ToResponse(reminder);
    }

    public async Task<ReminderResponse> UpdateAsync(
        Guid userId, Guid teamId, Guid reminderId, ReminderUpdateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        await RequireMembershipAsync(userId, teamId, cancellationToken);
        ValidateRequest(request);

        var reminder = await FindReminderAsync(teamId, reminderId, cancellationToken);
        if (reminder.Version != request.Version)
            throw CreateVersionConflict();

        var draft = CreateDraft(
            request.Title, request.Description, request.StartLocal, request.TimeZoneId,
            request.RepeatUnit, request.RepeatEvery
        );

        if (reminder.StartLocal != draft.StartLocal
            || reminder.TimeZoneId != draft.TimeZoneId
            || reminder.RepeatUnit != draft.RepeatUnit
            || reminder.RepeatEvery != draft.RepeatEvery)
        {
            SetNextOccurrence(draft, timeProvider.GetUtcNow().UtcDateTime, allowPastRecurringStart: true);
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
        return ToResponse(reminder);
    }

    public async Task DeleteAsync(
        Guid userId, Guid teamId, Guid reminderId, CancellationToken cancellationToken)
    {
        var member = await RequireMembershipAsync(userId, teamId, cancellationToken);
        if (member.Role != MemberRole.Admin)
            throw new ForbiddenException("Удалить напоминание может только администратор команды.");

        var reminder = await FindReminderAsync(teamId, reminderId, cancellationToken);
        reminderRepository.Remove(reminder);
        await SaveChangesAsync(reminder, cancellationToken);
    }

    private async Task<TeamMember> RequireMembershipAsync(
        Guid userId, Guid teamId, CancellationToken cancellationToken)
    {
        return await teamRepository.FindMemberAsync(teamId, userId, cancellationToken)
            ?? throw new ForbiddenException("У вас нет доступа к этой команде.");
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

    private static void ValidateRequest(object request)
    {
        var validationResults = new List<ValidationResult>();
        if (!Validator.TryValidateObject(
            request,
            new ValidationContext(request),
            validationResults,
            validateAllProperties: true))
        {
            var errorMessages = validationResults.Select(result => result.ErrorMessage);
            throw new ValidationException(string.Join(" ", errorMessages));
        }
    }

    private static Reminder CreateDraft(
        string title, string? description, DateTime? startLocal, string timeZoneId,
        RepeatUnit? repeatUnit, int? repeatEvery)
    {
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

    private static void SetNextOccurrence(Reminder reminder, DateTime utcNow, bool allowPastRecurringStart)
    {
        var firstFireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, 0);
        if (firstFireAt is null || firstFireAt == DateTime.MinValue || firstFireAt == DateTime.MaxValue)
            throw new ValidationException("Дата начала выходит за допустимый диапазон.");

        if (reminder.RepeatUnit is not null)
        {
            var firstRepeatAt = ScheduleCalculator.GetOccurrenceUtc(reminder, 1);
            if (firstRepeatAt is null || firstRepeatAt == DateTime.MaxValue)
                throw new ValidationException("При таком интервале невозможно рассчитать первое повторение.");
        }

        if (firstFireAt > utcNow || (allowPastRecurringStart && firstFireAt == utcNow))
        {
            reminder.NextOccurrenceNumber = 0;
            reminder.NextFireAt = firstFireAt;
            return;
        }

        if (!allowPastRecurringStart || reminder.RepeatUnit is null)
            throw new ValidationException("Время напоминания уже прошло.");

        var firstPossible = 1;
        var lastPossible = int.MaxValue;
        while (firstPossible < lastPossible)
        {
            var number = firstPossible + (lastPossible - firstPossible) / 2;
            var fireAt = ScheduleCalculator.GetOccurrenceUtc(reminder, number);
            if (fireAt is DateTime occurrence && occurrence < utcNow)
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

    private static ReminderResponse ToResponse(Reminder reminder)
    {
        return new ReminderResponse
        {
            ReminderId = reminder.Id,
            TeamId = reminder.TeamId,
            AuthorId = reminder.AuthorId,
            Title = reminder.Title,
            Description = reminder.Description,
            StartLocal = reminder.StartLocal,
            TimeZoneId = reminder.TimeZoneId,
            RepeatUnit = reminder.RepeatUnit,
            RepeatEvery = reminder.RepeatEvery,
            NextFireAt = reminder.NextFireAt,
            CreatedAt = reminder.CreatedAt,
            Version = reminder.Version
        };
    }
}
