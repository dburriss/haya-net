namespace Shop.Notifications.EmailGateway;

[Obsolete("The SMTP relay was switched off when SendGrid took over; nothing sends through it any more.")]
public static class SmtpRelaySettings
{
    public const string Host = "smtp.internal.example";
    public const int Port = 2525;
}

public static class LegacyTemplates
{
    /// <summary>Template ids from before the rename used underscores.</summary>
    public static string Modern(string id) => id.Replace('_', '-').ToLowerInvariant();
}
