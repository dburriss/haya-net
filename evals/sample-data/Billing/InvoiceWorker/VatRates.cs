namespace Shop.Billing.InvoiceWorker;

/// <summary>Country rates, only used by the quarterly VAT return export. Invoices use the single shop rate.</summary>
public static class VatRates
{
    private static readonly Dictionary<string, decimal> Standard = new()
    {
        ["NL"] = 21m,
        ["BE"] = 21m,
        ["DE"] = 19m,
        ["FR"] = 20m,
        ["LU"] = 17m
    };

    public const decimal ReducedPercent = 9m;

    public static decimal For(string country) => Standard.GetValueOrDefault(country, 21m);

    public static long IncludedIn(long grossCents, decimal percent) =>
        (long)Math.Round(grossCents * percent / (100m + percent), 0, MidpointRounding.AwayFromZero);
}
