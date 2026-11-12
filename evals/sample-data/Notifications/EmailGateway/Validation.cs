using System.Net.Mail;

namespace Shop.Notifications.EmailGateway;

public static class EmailGatewayRequestValidator
{
    private const int MaxSubjectLength = 200;
    private const int MaxAttachments = 3;

    public static IReadOnlyList<string> Validate(EmailGatewayRequest request)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(request.RequestId))
            problems.Add("RequestId is required");
        if (!EmailAddress.IsValid(request.To))
            problems.Add("To is not a valid address");
        if (string.IsNullOrWhiteSpace(request.Subject) || request.Subject.Length > MaxSubjectLength)
            problems.Add($"Subject must be 1 to {MaxSubjectLength} characters");
        if (string.IsNullOrWhiteSpace(request.TemplateId))
            problems.Add("TemplateId is required");
        if (request.Attachments is { Count: > MaxAttachments })
            problems.Add($"At most {MaxAttachments} attachments");
        return problems;
    }
}

public static class EmailAddress
{
    private const int MaxLength = 254;

    public static bool IsValid(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > MaxLength)
            return false;

        try
        {
            return new MailAddress(value.Trim()).Address.Length > 0;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
