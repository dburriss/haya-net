namespace Shop.Notifications.SmsGateway;

public static class PhoneMasks
{
    public static string Mask(string phone) =>
        phone.Length <= 4 ? phone : phone[..3] + new string('*', phone.Length - 6) + phone[^3..];
}

public static class SmsExtensions
{
    public static bool IsPromotional(this SmsGatewayRequest request) => request.Category == SmsCategory.Promotional;

    public static string Normalised(this string phone) =>
        new string(phone.Where(c => char.IsDigit(c) || c == '+').ToArray());

    public static SmsGatewayRequest WithFooter(this SmsGatewayRequest request, string footer) =>
        request with { Body = request.Body.TrimEnd() + footer };

    public static bool IsDutchMobile(this string phone) => phone.StartsWith("+316", StringComparison.Ordinal);
}
