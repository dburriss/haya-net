namespace Shop.Identity.AuthApi;

/// <summary>What the admin tooling lists for an account.</summary>
public record UserSummary(string Id, string Email, string MaskedEmail);

/// <summary>Account as it is written to the audit log.</summary>
public record UserSnapshot(string Id, string EmailDomain, DateTimeOffset TakenAt);

/// <summary>Account as returned to the signed-in customer.</summary>
public record UserView(string Id, string Email, bool PasswordSet);

public record TokenResponseDto(string access_token, string refresh_token, int expires_in, string token_type);

public static class UserMapper
{
    public static UserSummary ToSummary(UserRecord user) => new(user.Id, user.Email, MaskEmail(user.Email));

    public static UserSnapshot ToSnapshot(UserRecord user, DateTimeOffset now) =>
        new(user.Id, user.Email[(user.Email.IndexOf('@') + 1)..], now);

    public static UserView ToView(UserRecord user) => new(user.Id, user.Email, user.PasswordHash.Length > 0);

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at < 2) return email;
        return email[0] + new string('*', at - 1) + email[at..];
    }
}

public static class TokenMapper
{
    public static TokenResponseDto ToWire(IssuedTokens tokens) =>
        new(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresInSeconds, "Bearer");

    public static LoginAuditRow ToAudit(SignInContext context, bool succeeded) =>
        new(context.UserId, context.Device, context.Country, IpAddressRules.Mask(context.IpAddress), context.At, succeeded);
}
