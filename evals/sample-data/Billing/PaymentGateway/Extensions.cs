namespace Shop.Billing.PaymentGateway;

public static class GatewayExtensions
{
    public static bool IsExpired(this Authorisation authorisation, DateTimeOffset now) => authorisation.ExpiresAt <= now;

    public static TimeSpan Remaining(this Authorisation authorisation, DateTimeOffset now) =>
        authorisation.ExpiresAt > now ? authorisation.ExpiresAt - now : TimeSpan.Zero;

    public static string ProviderOf(this string taggedId) => Networks.Split(taggedId).Network;

    public static IEnumerable<ChargeRow> OnNetwork(this IEnumerable<ChargeRow> rows, string network) =>
        rows.Where(r => string.Equals(r.Network, network, StringComparison.OrdinalIgnoreCase));
}
