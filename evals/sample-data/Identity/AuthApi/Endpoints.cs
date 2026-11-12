namespace Shop.Identity.AuthApi;

public record PasswordChangeBody(string UserId, string Current, string Next);

/// <summary>HTTP surface of the service. Each method maps one route onto the entry class.</summary>
public static class AuthEndpoints
{
    public static readonly string[] Routes = { "POST /sessions", "POST /sessions/refresh", "PUT /users/{id}/password" };

    public static async Task<ProblemOr<TokenResponseDto>> PostSession(AuthApi api, SignInRequest body, DateTimeOffset now)
    {
        var response = await api.SignIn(body, now);
        if (!response.Succeeded) return ProblemOr<TokenResponseDto>.Fail(new ProblemBody(401, "InvalidCredentials", response.Message ?? ""));
        return ProblemOr<TokenResponseDto>.Ok(new TokenResponseDto(response.AccessToken!, response.RefreshToken!, response.ExpiresInSeconds, "Bearer"));
    }

    public static async Task<ProblemOr<TokenResponseDto>> PostRefresh(AuthApi api, RefreshRequest body, DateTimeOffset now)
    {
        var response = await api.Refresh(body, now);
        return response.Succeeded
            ? ProblemOr<TokenResponseDto>.Ok(new TokenResponseDto(response.AccessToken!, response.RefreshToken!, response.ExpiresInSeconds, "Bearer"))
            : ProblemOr<TokenResponseDto>.Fail(new ProblemBody(401, "TokenExpired", response.Message ?? ""));
    }

    public static async Task<ProblemBody?> PutPassword(AuthApi api, PasswordChangeBody body)
    {
        var error = await api.ChangePassword(body.UserId, body.Current, body.Next);
        return error is null ? null : new ProblemBody(422, "PasswordRejected", error);
    }
}

public record ProblemOr<T>(T? Value, ProblemBody? Problem)
{
    public static ProblemOr<T> Ok(T value) => new(value, null);

    public static ProblemOr<T> Fail(ProblemBody problem) => new(default, problem);
}
