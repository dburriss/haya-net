namespace Shop.Identity.AuthApi;

public enum AuthErrorCode
{
    InvalidCredentials = 1,
    AccountLocked = 2,
    TokenExpired = 3,
    TokenReused = 4,
    ResetThrottled = 5,
    PasswordRejected = 6,
    StepUpRequired = 7,
}

/// <summary>Base type for failures that the HTTP layer turns into a problem response.</summary>
public abstract class AuthException(AuthErrorCode code, string message) : Exception(message)
{
    public AuthErrorCode Code { get; } = code;

    public virtual int HttpStatus => Code switch
    {
        AuthErrorCode.AccountLocked => 423,
        AuthErrorCode.ResetThrottled => 429,
        AuthErrorCode.StepUpRequired => 401,
        AuthErrorCode.PasswordRejected => 422,
        _ => 401,
    };
}

public class InvalidCredentialsException() : AuthException(AuthErrorCode.InvalidCredentials, "Email or password is incorrect");

public class AccountLockedException(DateTimeOffset until)
    : AuthException(AuthErrorCode.AccountLocked, $"Account is locked until {until:u}")
{
    public DateTimeOffset Until { get; } = until;
}

public class TokenReuseException(string familyId)
    : AuthException(AuthErrorCode.TokenReused, "A refresh token was presented twice")
{
    public string FamilyId { get; } = familyId;
}

public class ResetThrottledException(TimeSpan retryAfter)
    : AuthException(AuthErrorCode.ResetThrottled, "A reset email was sent recently")
{
    public TimeSpan RetryAfter { get; } = retryAfter;
}

public class PasswordRejectedException(IReadOnlyList<string> problems)
    : AuthException(AuthErrorCode.PasswordRejected, string.Join("; ", problems))
{
    public IReadOnlyList<string> Problems { get; } = problems;
}

public static class ProblemDetailsFactory
{
    public static ProblemBody From(AuthException error) => new(error.HttpStatus, error.Code.ToString(), error.Message);
}

public record ProblemBody(int Status, string Code, string Detail);
