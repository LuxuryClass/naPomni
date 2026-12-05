using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Reminders.Core.Utils;

public static class SecretTokens
{
    private const int TokenByteCount = 32;

    public static string Generate()
    {
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenByteCount));
    }

    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token);

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
