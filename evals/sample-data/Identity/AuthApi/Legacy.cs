using System.Security.Cryptography;
using System.Text;

namespace Shop.Identity.AuthApi;

/// <summary>Verifies password hashes from the 2016 platform. Only reachable while the md5 fallback flag is on.</summary>
[Obsolete("Accounts are migrated to PBKDF2 at their next sign-in; remove once the last legacy hash is gone.")]
public static class LegacyMd5Hasher
{
    public static bool Verify(string password, string storedHex) =>
        string.Equals(Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(password))), storedHex, StringComparison.OrdinalIgnoreCase);
}

public static class LegacyHashDetector
{
    public static bool LooksLikeMd5(string stored) => stored.Length == 32 && stored.All(Uri.IsHexDigit);

    public static bool IsPbkdf2(string stored) => stored.Split('.').Length == 3;
}

public static class LegacyUsernames
{
    public static string ToEmail(string legacyName) => legacyName.Contains('@') ? legacyName : legacyName + "@legacy.shop.example";
}
