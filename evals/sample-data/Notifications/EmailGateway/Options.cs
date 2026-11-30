namespace Shop.Notifications.EmailGateway;

/// <summary>Settings bound from the "Email" section of appsettings.json.</summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    public string FromAddress { get; set; } = "no-reply@shop.example";

    public string? ReplyTo { get; set; }

    public AttachmentOptions Attachments { get; set; } = new();

    public BounceOptions Bounces { get; set; } = new();

    public ResendOptions Resend { get; set; } = new();

    public EmailFlags Flags { get; set; } = new();
}

public class AttachmentOptions
{
    public int MaxTotalMegabytes { get; set; } = 10;

    public string[] AllowedTypes { get; set; } = ["application/pdf", "image/png", "image/jpeg"];
}

public class BounceOptions
{
    public int SoftBounceLimit { get; set; } = 5;

    public int WindowDays { get; set; } = 14;
}

public class ResendOptions
{
    public int QueueLimit { get; set; } = 1000;

    public int RetryAfterMinutes { get; set; } = 10;
}

public class EmailFlags
{
    public bool AddListUnsubscribe { get; set; }

    public bool TrackOpens { get; set; }

    public bool SandboxMode { get; set; }
}
