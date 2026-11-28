using Reminders.Core.Models;

namespace Reminders.Core.Utils;

public static class ScheduleCalculator
{
    public static DateTime? GetOccurrenceUtc(Reminder reminder, int occurrenceNumber)
    {
        ArgumentNullException.ThrowIfNull(reminder);
        ArgumentOutOfRangeException.ThrowIfNegative(occurrenceNumber);

        var repeatUnit = reminder.RepeatUnit;
        var repeatEvery = reminder.RepeatEvery;

        if (repeatUnit is null && repeatEvery is not null)
            throw new ArgumentException("Для разового напоминания интервал повтора должен быть пустым.", nameof(reminder));

        if (repeatUnit is not null && repeatEvery is not > 0)
            throw new ArgumentException("Интервал повтора должен быть положителен.", nameof(reminder));

        if (repeatUnit is null && occurrenceNumber > 0)
            return null;

        var startLocal = DateTime.SpecifyKind(reminder.StartLocal, DateTimeKind.Unspecified);
        var totalIntervals = (long)repeatEvery.GetValueOrDefault() * occurrenceNumber;

        if (totalIntervals > int.MaxValue)
            return null;

        var offset = (int)totalIntervals;
        DateTime occurrenceLocal;

        try
        {
            occurrenceLocal = repeatUnit switch
            {
                null => startLocal,
                RepeatUnit.Day => startLocal.AddDays(offset),
                RepeatUnit.Week => startLocal.AddDays(offset * 7d),
                RepeatUnit.Month => startLocal.AddMonths(offset),
                RepeatUnit.Year => startLocal.AddYears(offset),
                _ => throw new ArgumentException("Неизвестная единица повтора.", nameof(reminder))
            };
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }

        var timeZone = TimeZoneInfo.FindSystemTimeZoneById(reminder.TimeZoneId);
        while (timeZone.IsInvalidTime(occurrenceLocal))
            occurrenceLocal = occurrenceLocal.AddMinutes(1);

        return TimeZoneInfo.ConvertTimeToUtc(occurrenceLocal, timeZone);
    }
}
