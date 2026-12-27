using Microsoft.AspNetCore.DataProtection;

namespace Reminders.Core.Security;

public sealed class SecretProtector
{
    private readonly IDataProtector protector;

    public SecretProtector(IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        protector = provider.CreateProtector("Reminders.TeamInviteToken.v1");
    }

    public string Protect(Guid teamId, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(secret);
        return protector.CreateProtector(teamId.ToString("N")).Protect(secret);
    }

    public string Unprotect(Guid teamId, string protectedSecret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(protectedSecret);
        return protector.CreateProtector(teamId.ToString("N")).Unprotect(protectedSecret);
    }
}
