namespace Shop.Billing.LedgerDb;

public record RoleGrant(string Role, string Privilege, string Object);

/// <summary>Database roles. The application can insert; nobody but the owner can change the table definition.</summary>
public static class Roles
{
    public const string App = "ledger_app";
    public const string Reader = "ledger_reader";
    public const string Owner = "ledger_owner";

    public static readonly IReadOnlyList<RoleGrant> Grants =
    [
        new(App, "insert, select", "ledger_entries"),
        new(Reader, "select", "ledger_entries"),
        new(Reader, "select", "v_account_balance"),
        new(Reader, "select", "v_order_ledger"),
        new(Reader, "select", "v_daily_postings"),
        new(Reader, "select", "accounts")
    ];

    public static IEnumerable<string> Script() =>
        Grants.Select(g => $"grant {g.Privilege} on {g.Object} to {g.Role};");
}
