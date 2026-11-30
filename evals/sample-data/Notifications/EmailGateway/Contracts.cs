namespace Shop.Notifications.EmailGateway;

public enum EmailCategory
{
    Transactional,
    Receipt,
    Invoice
}

public sealed record EmailAttachmentRef(string FileName, string StorageKey, string ContentType);

// Callers (Billing sends invoices, Checkout sends receipts) post this to the gateway.
public sealed record EmailGatewayRequest(
    string RequestId,
    string To,
    string Subject,
    string TemplateId,
    IReadOnlyDictionary<string, string> Variables,
    EmailCategory Category = EmailCategory.Transactional,
    IReadOnlyList<EmailAttachmentRef>? Attachments = null);

public enum EmailOutcome
{
    Accepted,
    Duplicate,
    Suppressed,
    Rejected
}

public sealed record EmailGatewayResponse(
    string RequestId,
    EmailOutcome Outcome,
    string? ProviderMessageId = null,
    string? Reason = null)
{
    public static EmailGatewayResponse Accepted(string requestId, string providerMessageId) =>
        new(requestId, EmailOutcome.Accepted, providerMessageId);

    public static EmailGatewayResponse Duplicate(string requestId) =>
        new(requestId, EmailOutcome.Duplicate, Reason: "Request id was already accepted");

    public static EmailGatewayResponse Suppressed(string requestId) =>
        new(requestId, EmailOutcome.Suppressed, Reason: "Address is on the suppression list");

    public static EmailGatewayResponse Rejected(string requestId, string reason) =>
        new(requestId, EmailOutcome.Rejected, Reason: reason);
}
