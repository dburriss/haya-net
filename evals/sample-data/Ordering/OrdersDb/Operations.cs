namespace Shop.Ordering.OrdersDb;

public record IndexDefinition(string Name, string Table, string[] Columns, bool Unique, string? Where = null)
{
    public string ToSql() =>
        $"create {(Unique ? "unique " : "")}index {Name} on {Table} ({string.Join(", ", Columns)}){(Where is null ? "" : $" where {Where}")};";
}

public static class IndexCatalog
{
    public static IReadOnlyList<IndexDefinition> All { get; } = new[]
    {
        new IndexDefinition("ix_orders_customer", "orders", ["customer_id", "placed_at desc"], false),
        new IndexDefinition("ix_orders_open", "orders", ["placed_at"], false, "status in ('Placed', 'Paid')"),
        new IndexDefinition("ux_order_requests_key", "order_requests", ["request_key"], true),
        new IndexDefinition("ix_order_lines_sku", "order_lines", ["sku"], false)
    };

    public static IEnumerable<string> Statements() => All.Select(i => i.ToSql());
}

public record RoleGrant(string Role, string Table, string[] Privileges);

/// <summary>Who may touch which table. The order service writes; everyone else reads through the view database.</summary>
public static class AccessPolicy
{
    public static IReadOnlyList<RoleGrant> Grants { get; } = new[]
    {
        new RoleGrant("orders_rw", "orders", ["select", "insert", "update"]),
        new RoleGrant("orders_rw", "order_lines", ["select", "insert"]),
        new RoleGrant("orders_rw", "order_requests", ["select", "insert"]),
        new RoleGrant("orders_ro", "orders", ["select"]),
        new RoleGrant("returns_rw", "orders", ["select"]),
        new RoleGrant("finance_ro", "orders", ["select"]),
        new RoleGrant("finance_ro", "order_lines", ["select"])
    };

    public static IEnumerable<string> Script() =>
        Grants.Select(g => $"grant {string.Join(", ", g.Privileges)} on {g.Table} to {g.Role};");
}

/// <summary>Housekeeping rules: how long rows of each table are kept in the primary store.</summary>
public record RetentionRule(string Table, string TimeColumn, TimeSpan KeepFor);

public static class RetentionPlan
{
    public static IReadOnlyList<RetentionRule> Rules { get; } = new[]
    {
        new RetentionRule("order_requests", "created_at", TimeSpan.FromDays(90)),
        new RetentionRule("orders", "placed_at", TimeSpan.FromDays(365 * 7))
    };

    public static string DeleteSql(RetentionRule rule) =>
        $"delete from {rule.Table} where {rule.TimeColumn} < now() - interval '{(int)rule.KeepFor.TotalDays} days';";
}

public static class StatusDomain
{
    public static readonly string[] Allowed = ["Placed", "Paid", "Dispatched", "Delivered", "Cancelled"];

    public static string CheckConstraint =>
        $"alter table orders add constraint ck_orders_status check (status in ({string.Join(", ", Allowed.Select(s => $"'{s}'"))}));";
}

public static class OrdersDbSettings
{
    public const int PoolMin = 4;
    public const int PoolMax = 40;
    public const int StatementTimeoutMs = 5_000;
    public const string ApplicationName = "ordering";

    public static string ConnectionString(string host, string database) =>
        $"Host={host};Database={database};Maximum Pool Size={PoolMax};Minimum Pool Size={PoolMin};Application Name={ApplicationName};Options=-c statement_timeout={StatementTimeoutMs}";
}

public static class MigrationScript
{
    public static string Render(IEnumerable<Migration> migrations) =>
        string.Join("\n\n", migrations.Select(m => $"-- {m.Version}: {m.Name}\n{m.Sql.Trim()}"));

    [Obsolete("Superseded by order_requests; the column was dropped in migration 4.")]
    public const string LegacyRequestKeyColumn = "alter table orders add column request_key text;";
}

public static class VacuumHints
{
    public static string For(string table) => $"alter table {table} set (autovacuum_vacuum_scale_factor = 0.05);";

    public static IEnumerable<string> All() => new[] { "orders", "order_requests" }.Select(For);
}

public static class SqlHelpers
{
    public static string Quote(string identifier) => "\"" + identifier.Replace("\"", "\"\"") + "\"";

    public static string InList(IEnumerable<string> values) => string.Join(", ", values.Select(v => "'" + v.Replace("'", "''") + "'"));

    public static string Limit(int n) => $"limit {Math.Clamp(n, 1, 1_000)}";
}

public static class PartitionPlan
{
    public static string MonthlyPartition(string table, int year, int month) =>
        $"create table {table}_{year}{month:D2} partition of {table} for values from ('{year}-{month:D2}-01') to ('{(month == 12 ? year + 1 : year)}-{(month == 12 ? 1 : month + 1):D2}-01');";

    public static IEnumerable<string> NextMonths(string table, DateTime from, int count) =>
        Enumerable.Range(0, count).Select(i => from.AddMonths(i)).Select(d => MonthlyPartition(table, d.Year, d.Month));
}

public record ReplicaSettings(string Host, int Port, bool ReadOnly);

public static class Topology
{
    public static readonly ReplicaSettings Primary = new("orders-db-primary", 5432, false);
    public static readonly ReplicaSettings[] Replicas = [new("orders-db-replica-1", 5432, true), new("orders-db-replica-2", 5432, true)];

    public static ReplicaSettings PickReplica(int seed) => Replicas[Math.Abs(seed) % Replicas.Length];
}

public static class ExtraTables
{
    public const string OrderStatusHistory = """
        create table order_status_history (
          order_id uuid not null references orders(id),
          from_status text not null,
          to_status text not null,
          changed_at timestamptz not null default now(),
          actor text
        );
        """;

    public const string OrderAddresses = """
        create table order_addresses (
          order_id uuid not null references orders(id),
          kind text not null,
          line1 text not null, line2 text, postal_code text not null, city text not null, country char(2) not null,
          primary key (order_id, kind)
        );
        """;

    public const string OrderOutbox = """
        create table order_outbox (
          id uuid primary key, order_id uuid not null, type text not null, payload jsonb not null,
          created_at timestamptz not null default now(), published_at timestamptz
        );
        """;
}
