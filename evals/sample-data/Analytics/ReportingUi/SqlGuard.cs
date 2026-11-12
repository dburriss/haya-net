using System.Text.RegularExpressions;

namespace Shop.Analytics.ReportingUi;

/// <summary>Last line of defence before a tile's SQL goes to the warehouse.</summary>
public static partial class SqlGuard
{
    // A tile with no LIMIT of its own gets this one, so a forgotten filter cannot pull a whole table into the page.
    public const int DefaultRowLimit = 1000;

    private static readonly string[] Forbidden = ["INSERT", "UPDATE", "DELETE", "MERGE", "DROP", "ALTER", "TRUNCATE", "CREATE"];

    public static string Prepare(string sql)
    {
        var trimmed = sql.Trim().TrimEnd(';');
        var first = trimmed.Split(' ', 2)[0];
        if (!first.Equals("SELECT", StringComparison.OrdinalIgnoreCase) && !first.Equals("WITH", StringComparison.OrdinalIgnoreCase))
            throw new UnsafeSqlException("only SELECT statements are allowed");

        foreach (var word in Forbidden)
            if (WordPattern(word).IsMatch(trimmed))
                throw new UnsafeSqlException($"contains {word}");

        return LimitPattern().IsMatch(trimmed) ? trimmed : $"{trimmed} LIMIT {DefaultRowLimit}";
    }

    private static Regex WordPattern(string word) => new($@"\b{word}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    [GeneratedRegex(@"\bLIMIT\s+\d+\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LimitPattern();
}
