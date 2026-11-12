namespace Shop.Notifications.EmailGateway;

public record AttachmentInfo(string FileName, string ContentType, long Bytes);

public class AttachmentPolicy(EmailOptions options)
{
    // SendGrid refuses messages above 30 MB in total; mailbox providers are stricter, so the ceiling here is lower.
    public const long DefaultMaxTotalBytes = 7L * 1024 * 1024;

    public long MaxTotalBytes =>
        options.Attachments.MaxTotalMegabytes > 0 ? options.Attachments.MaxTotalMegabytes * 1024L * 1024 : DefaultMaxTotalBytes;

    public void Check(IReadOnlyList<AttachmentInfo> attachments)
    {
        foreach (var attachment in attachments)
        {
            if (!options.Attachments.AllowedTypes.Contains(attachment.ContentType, StringComparer.OrdinalIgnoreCase))
                throw new AttachmentRejectedException(attachment.FileName, $"{attachment.ContentType} is not allowed");
        }

        var total = attachments.Sum(a => a.Bytes);
        if (total > MaxTotalBytes)
            throw new AttachmentRejectedException(attachments[0].FileName, $"{total} bytes is over the {MaxTotalBytes} byte limit");
    }
}
