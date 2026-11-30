namespace Shop.Billing.LedgerService;

/// <summary>Entries from the pre-2022 ledger came as a single signed amount per account.</summary>
public static class LegacyEntries
{
    [Obsolete("Only the 2021 migration tool used the signed-amount format.")]
    public static LedgerEntry FromSigned(string reference, string orderId, IReadOnlyDictionary<string, long> signedByAccount) =>
        new(reference, orderId, signedByAccount
            .Select(kv => new LedgerLine(kv.Key, kv.Value >= 0 ? Side.Debit : Side.Credit, Math.Abs(kv.Value)))
            .ToList());

    public static string Reference(string orderId, int sequence) => $"legacy:{orderId}:{sequence:000}";
}
