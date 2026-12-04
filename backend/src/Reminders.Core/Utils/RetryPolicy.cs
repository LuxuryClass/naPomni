namespace Reminders.Core.Utils;

public static class RetryPolicy
{
    private static readonly int[] DelayMinutes = [1, 2, 4, 8, 16, 32, 60];

    public static TimeSpan GetDelay(int attempt, TimeSpan? retryAfter = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(attempt);

        var delayIndex = Math.Min(attempt, DelayMinutes.Length) - 1;
        var delay = TimeSpan.FromMinutes(DelayMinutes[delayIndex]);

        if (retryAfter is TimeSpan serverDelay && serverDelay > delay)
        {
            return serverDelay;
        }

        return delay;
    }
}
