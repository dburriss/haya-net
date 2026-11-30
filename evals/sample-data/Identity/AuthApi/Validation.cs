namespace Shop.Identity.AuthApi;

public static class EmailAddress
{
    public static string Normalise(string raw) => raw.Trim().ToLowerInvariant();
}

public static class PasswordPolicy
{
    public const int MinLength = 12;
    public const int MaxLength = 128;

    public static IReadOnlyList<string> Check(string password, string email)
    {
        var problems = new List<string>();
        if (password.Length < MinLength || password.Length > MaxLength)
            problems.Add($"Password must be {MinLength} to {MaxLength} characters");
        if (password.All(char.IsLetter))
            problems.Add("Password needs at least one digit or symbol");

        // The part of the address before the @ is too guessable to be part of a password.
        var localPart = email.Split('@')[0];
        if (localPart.Length >= 3 && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
            problems.Add("Password must not contain your email name");
        return problems;
    }
}
