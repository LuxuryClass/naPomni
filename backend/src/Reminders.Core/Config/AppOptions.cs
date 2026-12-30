namespace Reminders.Core.Config;

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string BaseUrl { get; set; } = string.Empty;

    internal bool HasValidBaseUrl()
    {
        return Uri.TryCreate(BaseUrl, UriKind.Absolute, out var uri)
            && uri.IsWellFormedOriginalString()
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            && uri.UserInfo.Length == 0
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0;
    }
}
