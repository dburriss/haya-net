namespace Shop.Notifications.EmailGateway;

public class AttachmentRejectedException(string fileName, string reason)
    : Exception($"Attachment {fileName} was rejected: {reason}")
{
    public string FileName { get; } = fileName;
}

public class TemplateVariableMissingException(string templateId, string variable)
    : Exception($"Template {templateId} needs variable '{variable}'");

public class BounceFeedException(string message, Exception? inner = null) : Exception(message, inner);
