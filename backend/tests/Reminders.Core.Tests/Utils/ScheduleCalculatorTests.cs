using Reminders.Core.Models;
using Reminders.Core.Utils;

namespace Reminders.Core.Tests.Utils;

public class ScheduleCalculatorTests
{
    private const string NewYorkTimeZoneId = "America/New_York";

    [Fact]
    public void OneTimeReminderHasOnlyOccurrenceZero()
    {
        var reminder = CreateReminder(new DateTime(2025, 1, 15, 10, 0, 0));

        var first = ScheduleCalculator.GetOccurrenceUtc(reminder, 0);
        var second = ScheduleCalculator.GetOccurrenceUtc(reminder, 1);

        Assert.Equal(new DateTime(2025, 1, 15, 10, 0, 0, DateTimeKind.Utc), first);
        Assert.Equal(DateTimeKind.Utc, first?.Kind);
        Assert.Null(second);
    }

    [Theory]
    [InlineData(RepeatUnit.Day, 2025, 1, 7)]
    [InlineData(RepeatUnit.Week, 2025, 2, 12)]
    [InlineData(RepeatUnit.Month, 2025, 7, 1)]
    [InlineData(RepeatUnit.Year, 2031, 1, 1)]
    public void RepeatingReminderCountsIntervalsFromStart(
        RepeatUnit repeatUnit,
        int expectedYear,
        int expectedMonth,
        int expectedDay)
    {
        var reminder = CreateReminder(
            new DateTime(2025, 1, 1, 10, 0, 0),
            repeatUnit,
            repeatEvery: 2
        );

        var expected = new DateTime(expectedYear, expectedMonth, expectedDay, 10, 0, 0, DateTimeKind.Utc);
        var actual = ScheduleCalculator.GetOccurrenceUtc(reminder, 3);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void MonthlyReminderUsesOriginalDayAfterShortMonth()
    {
        var reminder = CreateReminder(
            new DateTime(2025, 1, 31, 10, 0, 0),
            RepeatUnit.Month,
            repeatEvery: 1
        );

        var february = ScheduleCalculator.GetOccurrenceUtc(reminder, 1);
        var march = ScheduleCalculator.GetOccurrenceUtc(reminder, 2);

        Assert.Equal(new DateTime(2025, 2, 28, 10, 0, 0, DateTimeKind.Utc), february);
        Assert.Equal(new DateTime(2025, 3, 31, 10, 0, 0, DateTimeKind.Utc), march);
    }

    [Fact]
    public void ReminderKeepsLocalHourWhenUtcOffsetChanges()
    {
        var reminder = CreateReminder(
            new DateTime(2025, 1, 15, 10, 0, 0),
            RepeatUnit.Month,
            repeatEvery: 6,
            timeZoneId: NewYorkTimeZoneId
        );

        var january = ScheduleCalculator.GetOccurrenceUtc(reminder, 0);
        var july = ScheduleCalculator.GetOccurrenceUtc(reminder, 1);

        Assert.Equal(new DateTime(2025, 1, 15, 15, 0, 0, DateTimeKind.Utc), january);
        Assert.Equal(new DateTime(2025, 7, 15, 14, 0, 0, DateTimeKind.Utc), july);
    }

    [Theory]
    [InlineData(3, 9, 2, 30, 7, 0)]
    [InlineData(11, 2, 1, 30, 6, 30)]
    public void ReminderUsesExpectedTimeAtClockChanges(
        int month, int day,
        int localHour, int localMinute,
        int utcHour, int utcMinute)
    {
        var reminder = CreateReminder(
            new DateTime(2025, month, day, localHour, localMinute, 0),
            timeZoneId: NewYorkTimeZoneId
        );

        var expected = new DateTime(2025, month, day, utcHour, utcMinute, 0, DateTimeKind.Utc);
        var actual = ScheduleCalculator.GetOccurrenceUtc(reminder, 0);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(RepeatUnit.Day, null)]
    [InlineData(RepeatUnit.Day, 0)]
    [InlineData(RepeatUnit.Day, -1)]
    [InlineData(null, 2)]
    public void InvalidRepeatSettingsAreRejected(RepeatUnit? repeatUnit, int? repeatEvery)
    {
        var reminder = CreateReminder(
            new DateTime(2025, 1, 15, 10, 0, 0),
            repeatUnit,
            repeatEvery
        );

        Assert.Throws<ArgumentException>(() => ScheduleCalculator.GetOccurrenceUtc(reminder, 0));
    }

    private static Reminder CreateReminder(
        DateTime startLocal,
        RepeatUnit? repeatUnit = null,
        int? repeatEvery = null,
        string timeZoneId = "UTC")
    {
        return new Reminder
        {
            StartLocal = startLocal,
            TimeZoneId = timeZoneId,
            RepeatUnit = repeatUnit,
            RepeatEvery = repeatEvery
        };
    }
}
