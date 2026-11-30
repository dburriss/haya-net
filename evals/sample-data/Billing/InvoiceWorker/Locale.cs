using System.Globalization;

namespace Shop.Billing.InvoiceWorker;

public static class InvoiceLocale
{
    private static readonly Dictionary<string, string> ByCurrency = new()
    {
        ["EUR"] = "nl-NL",
        ["GBP"] = "en-GB",
        ["SEK"] = "sv-SE"
    };

    public static CultureInfo For(string currency, InvoicingOptions options) =>
        CultureInfo.GetCultureInfo(ByCurrency.GetValueOrDefault(currency, options.DefaultLocale));

    public static string FormatMoney(long cents, string currency, InvoicingOptions options) =>
        (cents / 100m).ToString("N2", For(currency, options));
}
