namespace Shop.Notifications.EmailGateway;

public static class EmailExtensions
{
    public static bool IsInvoice(this EmailGatewayRequest request) => request.Category == EmailCategory.Invoice;

    public static string Domain(this string address)
    {
        var at = address.LastIndexOf('@');
        return at < 0 ? "" : address[(at + 1)..].ToLowerInvariant();
    }

    public static IEnumerable<string> Domains(this IEnumerable<EmailGatewayRequest> requests) =>
        requests.Select(r => r.To.Domain()).Where(d => d.Length > 0).Distinct();

    public static EmailGatewayRequest WithRequestId(this EmailGatewayRequest request, string id) => request with { RequestId = id };
}
