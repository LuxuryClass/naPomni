namespace Reminders.Core.Validation;

internal static class RequestText
{
    public const string NoControlCharacters = @"^[^\u0000-\u001F\u007F-\u009F]*$";

    public static string? TrimToNull(string? value)
    {
        if (value?.Any(char.IsControl) == true)
            return value;

        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
