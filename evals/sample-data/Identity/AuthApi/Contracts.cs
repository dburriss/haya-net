namespace Shop.Identity.AuthApi;

public record SignInRequest(string Email, string Password);

public record RefreshRequest(string RefreshToken);

public record SignInResponse(bool Succeeded, string? AccessToken, string? RefreshToken, int ExpiresInSeconds, string? Message)
{
    public static SignInResponse Issued(IssuedTokens tokens) =>
        new(true, tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresInSeconds, null);

    public static SignInResponse Failed(string message) => new(false, null, null, 0, message);
}
