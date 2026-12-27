using Microsoft.AspNetCore.Identity;
using Reminders.Core.Models;

namespace Reminders.Core.Security;

public class PasswordHasher
{
    private readonly IPasswordHasher<User> identityHasher;

    public PasswordHasher(IPasswordHasher<User> identityHasher)
    {
        this.identityHasher = identityHasher;
    }

    public string HashPassword(User user, string password) => identityHasher.HashPassword(user, password);

    public bool VerifyPassword(User user, string password)
    {
        var result = VerifyHashedPassword(user, user.PasswordHash, password);
        return result is PasswordVerificationResult.Success or PasswordVerificationResult.SuccessRehashNeeded;
    }

    public PasswordVerificationResult VerifyHashedPassword(User user, string hashedPassword, string providedPassword)
    {
        return identityHasher.VerifyHashedPassword(user, hashedPassword, providedPassword);
    }
}
