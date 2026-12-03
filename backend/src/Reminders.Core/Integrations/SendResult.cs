namespace Reminders.Core.Integrations;

public sealed class SendResult
{
    public SendStatus Status { get; }
    public string? ErrorMessage { get; }
    public bool MarkTargetBroken { get; }
    public TimeSpan? RetryAfter { get; }

    private SendResult(SendStatus status, string? errorMessage, bool markTargetBroken, TimeSpan? retryAfter)
    {
        Status = status;
        ErrorMessage = errorMessage;
        MarkTargetBroken = markTargetBroken;
        RetryAfter = retryAfter;
    }

    public static SendResult Success()
    {
        return new SendResult(SendStatus.Succeeded, null, false, null);
    }

    public static SendResult TransientFailure(string errorMessage, TimeSpan? retryAfter = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        if (retryAfter is TimeSpan delay)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(delay, TimeSpan.Zero, nameof(retryAfter));
        }

        return new SendResult(SendStatus.TransientFailure, errorMessage, false, retryAfter);
    }

    public static SendResult PermanentFailure(string errorMessage, bool markTargetBroken = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(errorMessage);
        return new SendResult(SendStatus.PermanentFailure, errorMessage, markTargetBroken, null);
    }
}
