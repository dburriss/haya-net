namespace Shop.Identity.AuthApi;

public enum SensitiveAction { ChangeEmail, AddPaymentMethod, ViewStatements, DeleteAccount }

public static class ActionGrace
{
    // Minutes after a sign-in during which the action does not ask for the password again.
    public static int Minutes(SensitiveAction action) => action switch
    {
        SensitiveAction.ChangeEmail => 5,
        SensitiveAction.AddPaymentMethod => 10,
        SensitiveAction.ViewStatements => 30,
        SensitiveAction.DeleteAccount => 0,
        _ => 0
    };
}

public static class DeviceTrust
{
    public static int Multiplier(bool trustedDevice) => trustedDevice ? 3 : 1;
}

public static class ReauthLimits
{
    public static readonly TimeSpan Ceiling = TimeSpan.FromMinutes(12);

    // Slow clients are given no credit for the time their request spent in transit.
    public const int TransitAllowanceMs = 45_000;
}

/// <summary>How long after signing in a customer may repeat a sensitive action without typing the password again.</summary>
public static class ReauthWindow
{
    public static TimeSpan For(SensitiveAction action, bool trustedDevice)
    {
        var window = TimeSpan.FromMinutes(ActionGrace.Minutes(action) * DeviceTrust.Multiplier(trustedDevice));
        if (window > ReauthLimits.Ceiling) window = ReauthLimits.Ceiling;
        return window - TimeSpan.FromMilliseconds(ReauthLimits.TransitAllowanceMs);
    }
}
