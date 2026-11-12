namespace Shop.Billing.InvoiceWorker;

public static class InvoiceFlags
{
    public const string AttachPdf = "attach-pdf";
    public const string DeadLetterPoison = "dead-letter-poison";
    public const string UseCustomerLocale = "use-customer-locale";
}

public class InvoiceFeatureSet(IReadOnlyDictionary<string, bool> flags)
{
    public bool IsOn(string flag) => flags.TryGetValue(flag, out var on) && on;
}
