namespace Shop.Ordering.Common;

/// <summary>An amount in one currency. Arithmetic across currencies is refused rather than guessed at.</summary>
public readonly record struct Money(decimal Amount, string Currency)
{
    private static readonly Dictionary<string, int> Decimals = new()
    {
        ["EUR"] = 2,
        ["USD"] = 2,
        ["GBP"] = 2,
        ["JPY"] = 0
    };

    public static Money Zero(string currency) => new(0m, currency);

    public static Money FromCents(long cents, string currency) =>
        new(cents / (decimal)Math.Pow(10, DecimalsOf(currency)), currency);

    public long ToCents() => (long)Math.Round(Amount * (decimal)Math.Pow(10, DecimalsOf(Currency)), MidpointRounding.AwayFromZero);

    public bool IsZero => Amount == 0m;

    public static Money operator +(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount + right.Amount, left.Currency);
    }

    public static Money operator -(Money left, Money right)
    {
        EnsureSameCurrency(left, right);
        return new Money(left.Amount - right.Amount, left.Currency);
    }

    public Money Times(int quantity) => new(Amount * quantity, Currency);

    public Money Rounded() => new(Math.Round(Amount, DecimalsOf(Currency), MidpointRounding.AwayFromZero), Currency);

    /// <summary>Splits the amount by weight; the remainder goes to the first shares so the parts always add up.</summary>
    public IReadOnlyList<Money> Split(params int[] weights)
    {
        var total = weights.Sum();
        if (total <= 0) throw new ArgumentException("At least one weight must be positive", nameof(weights));

        var cents = ToCents();
        var shares = weights.Select(w => cents * w / total).ToArray();
        var remainder = cents - shares.Sum();
        for (var i = 0; remainder > 0; i = (i + 1) % shares.Length, remainder--) shares[i]++;
        var currency = Currency;
        return shares.Select(s => FromCents(s, currency)).ToList();
    }

    public override string ToString() => $"{Amount.ToString($"F{DecimalsOf(Currency)}", System.Globalization.CultureInfo.InvariantCulture)} {Currency}";

    private static int DecimalsOf(string currency) => Decimals.GetValueOrDefault(currency, 2);

    private static void EnsureSameCurrency(Money left, Money right)
    {
        if (left.Currency != right.Currency)
            throw new InvalidOperationException($"Cannot combine {left.Currency} with {right.Currency}");
    }
}
