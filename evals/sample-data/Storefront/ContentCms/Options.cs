namespace Shop.Storefront.ContentCms;

/// <summary>Settings bound from the <c>ContentCms</c> section of appsettings.</summary>
public class ContentCmsOptions
{
    public const string SectionName = "ContentCms";

    public PublishingOptions Publishing { get; set; } = new();
    public MediaOptions Media { get; set; } = new();
    public RetentionOptions Retention { get; set; } = new();
    public string[] Locales { get; set; } = { "nl-NL", "en-GB" };
    public string FallbackLocale { get; set; } = "nl-NL";
}

public class PublishingOptions
{
    public bool RequireApproval { get; set; } = false;
    public int MaxHeadlineLength { get; set; } = 70;
    public int SchedulingHorizonDays { get; set; } = 180;
}

public class MediaOptions
{
    public long MaxUploadBytes { get; set; } = 5_242_880;
    public string[] AllowedContentTypes { get; set; } = { "image/jpeg", "image/png", "image/webp" };
    public int MinWidthPixels { get; set; } = 1200;
}

public class RetentionOptions
{
    public int DraftDays { get; set; } = 14;
    public int AuditDays { get; set; } = 365;
}
