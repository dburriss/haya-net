namespace Shop.Catalog.ProductImporter;

public class NameCleaner(ImportOptions options)
{
    public string Clean(string raw)
    {
        var collapsed = string.Join(' ', raw.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var titled = collapsed.Length > 0 && collapsed.All(c => !char.IsLower(c)) ? ToTitle(collapsed) : collapsed;
        return titled.Length <= options.MaxNameLength ? titled : titled[..options.MaxNameLength].TrimEnd();
    }

    private static string ToTitle(string shouting) =>
        string.Join(' ', shouting.Split(' ').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));
}

public class CurrencyGate
{
    private static readonly HashSet<string> Accepted = new(StringComparer.OrdinalIgnoreCase) { "EUR", "GBP" };

    public bool Allows(string currency) => Accepted.Contains(currency.Trim());
}
