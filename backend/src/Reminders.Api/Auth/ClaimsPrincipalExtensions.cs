using System.Security.Claims;

namespace Reminders.Api.Auth;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal? principal, out Guid userId)
    {
        userId = default;
        return principal?.Identity is ClaimsIdentity { IsAuthenticated: true } identity
            && Guid.TryParse(identity.FindFirst(ClaimTypes.NameIdentifier)?.Value, out userId)
            && userId != Guid.Empty;
    }
}
