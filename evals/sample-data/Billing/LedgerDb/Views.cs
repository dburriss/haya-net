namespace Shop.Billing.LedgerDb;

public record ViewDefinition(string Name, string Sql);

/// <summary>Read models for finance. They are views, so they can never drift from the entries.</summary>
public static class LedgerViews
{
    public static readonly IReadOnlyList<ViewDefinition> All =
    [
        new("v_account_balance", """
            create or replace view v_account_balance as
            select account,
                   sum(case when side = 'D' then amount_cents else -amount_cents end) as net_debit_cents
            from ledger_entries
            group by account;
            """),
        new("v_order_ledger", """
            create or replace view v_order_ledger as
            select order_id, reference, account, side, amount_cents, posted_at
            from ledger_entries
            order by order_id, posted_at, line_no;
            """),
        new("v_daily_postings", """
            create or replace view v_daily_postings as
            select date_trunc('day', posted_at) as day, count(distinct reference) as entries, sum(amount_cents) / 2 as volume_cents
            from ledger_entries
            group by 1;
            """)
    ];

    public static IEnumerable<string> Names => All.Select(v => v.Name);
}
