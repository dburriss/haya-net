using System.Net;

namespace Shop.Notifications.EmailGateway;

public sealed record EmailMessage(string RequestId, string To, string Subject, string Html, EmailCategory Category)
{
    public static EmailMessage From(EmailGatewayRequest request) => new(
        request.RequestId,
        request.To.Trim().ToLowerInvariant(),
        request.Subject.Trim(),
        Templates.Render(request.TemplateId, request.Variables),
        request.Category);
}

public static class Templates
{
    private static readonly Dictionary<string, string> Bodies = new()
    {
        ["order-confirmation"] = "<h1>Thanks for your order</h1><p>Order {{orderId}} is confirmed.</p>",
        ["invoice-issued"] = "<p>Your invoice {{invoiceNumber}} for {{amount}} is attached.</p>",
        ["password-reset"] = "<p>Use this link within 30 minutes: {{link}}</p>"
    };

    public static string Render(string templateId, IReadOnlyDictionary<string, string> variables)
    {
        if (!Bodies.TryGetValue(templateId, out var body))
            throw new KeyNotFoundException($"Unknown template {templateId}");

        foreach (var (name, value) in variables)
            body = body.Replace("{{" + name + "}}", WebUtility.HtmlEncode(value));
        return body;
    }
}

// Tracks request ids for a sliding window. Entries older than the window are forgotten on the next call.
public sealed class DeduplicationWindow(TimeSpan window)
{
    private readonly Dictionary<string, DateTimeOffset> _claims = new();
    private readonly object _gate = new();

    public bool TryClaim(string requestId, DateTimeOffset now)
    {
        lock (_gate)
        {
            ExpireBefore(now - window);
            if (_claims.ContainsKey(requestId))
                return false;

            _claims[requestId] = now;
            return true;
        }
    }

    public void Release(string requestId)
    {
        lock (_gate)
            _claims.Remove(requestId);
    }

    private void ExpireBefore(DateTimeOffset cutoff)
    {
        foreach (var key in _claims.Where(c => c.Value < cutoff).Select(c => c.Key).ToList())
            _claims.Remove(key);
    }
}

// Addresses that bounced hard or complained. The gateway never sends to them again.
public sealed class SuppressionList
{
    private readonly HashSet<string> _addresses = new(StringComparer.OrdinalIgnoreCase)
    {
        "bounce@example.invalid",
        "complaint@example.invalid"
    };

    public bool Contains(string address) => _addresses.Contains(address.Trim());
}

public sealed class EmailProviderException(string message) : Exception(message);

public sealed record SendGridReceipt(string MessageId);

public sealed record SendGridAddress(string Email, string? Name = null);

public sealed record SendGridPersonalization(SendGridAddress[] To);

public sealed record SendGridContent(string Type, string Value);

public sealed record SendGridPayload(
    SendGridAddress From,
    SendGridPersonalization[] Personalizations,
    string Subject,
    SendGridContent[] Content)
{
    public static SendGridPayload FromMessage(EmailMessage message) => new(
        new SendGridAddress("no-reply@shop.example", "Shop"),
        [new SendGridPersonalization([new SendGridAddress(message.To)])],
        message.Subject,
        [new SendGridContent("text/html", message.Html)]);
}
