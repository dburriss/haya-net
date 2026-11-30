namespace Shop.Notifications.SmsGateway;

public static class SmsRequestValidator
{
    // Three concatenated GSM-7 segments. Longer bodies would be billed as four or more parts.
    public const int MaxBodyLength = 459;

    public static IReadOnlyList<string> Validate(SmsGatewayRequest request)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(request.RequestId))
            problems.Add("RequestId is required");
        if (!PhoneNumber.IsE164(request.To))
            problems.Add("To must be an E.164 number");
        if (string.IsNullOrWhiteSpace(request.Body) || request.Body.Trim().Length > MaxBodyLength)
            problems.Add($"Body must be 1 to {MaxBodyLength} characters");
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZone, out _))
            problems.Add($"Unknown time zone {request.TimeZone}");
        return problems;
    }
}

public static class PhoneNumber
{
    public static bool IsE164(string? value) =>
        value is not null
        && value.Length is >= 8 and <= 16
        && value[0] == '+'
        && value.Skip(1).All(c => char.IsDigit(c));
}
