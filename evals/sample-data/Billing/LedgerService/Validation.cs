namespace Shop.Billing.LedgerService;

public class EntryValidator
{
    public string? Validate(LedgerEntry entry)
    {
        if (string.IsNullOrWhiteSpace(entry.Reference)) return "reference_missing";
        if (entry.Lines.Count < 2) return "needs_two_lines";
        if (entry.Lines.Any(l => l.AmountCents <= 0)) return "non_positive_amount";

        var unknown = entry.Lines.FirstOrDefault(l => !ChartOfAccounts.Known.Contains(l.Account));
        if (unknown is not null) return $"unknown_account:{unknown.Account}";

        // Debits and credits are compared as whole cents, no tolerance.
        return entry.Debits == entry.Credits ? null : "unbalanced";
    }
}
