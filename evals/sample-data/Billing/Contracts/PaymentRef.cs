namespace Shop.Billing.Contracts;

/// <summary>
/// Points at a payment held by one card network: `{network}:{provider id}`. The network travels with the id so a later
/// capture or refund goes back to the provider that took the money.
/// </summary>
public readonly record struct PaymentRef(string Network, string Id)
{
    public const string DefaultNetwork = "stripe";

    public static PaymentRef Parse(string tagged, string defaultNetwork = DefaultNetwork)
    {
        var at = tagged.IndexOf(':');
        return at < 0
            ? new PaymentRef(defaultNetwork, tagged)
            : new PaymentRef(tagged[..at], tagged[(at + 1)..]);
    }

    public static PaymentRef ForOrder(string network, string orderId) => new(network, $"ch_{orderId}");

    public bool IsOn(string network) => string.Equals(Network, network, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => $"{Network}:{Id}";
}
