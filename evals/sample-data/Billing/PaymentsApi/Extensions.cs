namespace Shop.Billing.PaymentsApi;

public static class PaymentExtensions
{
    public static bool IsDeclined(this PaymentResult result) => !result.Authorised;

    public static string Describe(this PaymentResult result) =>
        result.Authorised ? $"authorised ({result.Reference})" : $"declined ({result.FailureCode})";

    public static string Cents(this long amountInCents) => Money.Decimal(amountInCents);

    public static IEnumerable<T> NotNull<T>(this IEnumerable<T?> source) where T : class => source.Where(x => x is not null)!;
}

public static class CurrencyCodes
{
    public const string Euro = "EUR";
    public const string Sterling = "GBP";

    public static bool IsKnown(string code, IEnumerable<string> allowed) =>
        allowed.Contains(code, StringComparer.OrdinalIgnoreCase);
}
