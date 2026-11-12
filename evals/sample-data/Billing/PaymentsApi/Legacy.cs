using System.Globalization;

namespace Shop.Billing.PaymentsApi;

/// <summary>Parsers kept for the old partner integration that still posts amounts as decimal strings.</summary>
public static class LegacyAmounts
{
    [Obsolete("Partners send AmountCents now; remove once the 2023 integration is switched off.")]
    public static long FromDecimalString(string amount) =>
        (long)Math.Round(decimal.Parse(amount, CultureInfo.InvariantCulture) * 100m, MidpointRounding.AwayFromZero);

    public static string Normalise(string raw) => raw.Trim().Replace(',', '.');
}
