namespace Shop.Billing.LedgerService;

public class PostingException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public class PeriodClosedException(string period) : PostingException("period_closed", $"Period {period} is closed for postings");

public class UnknownAccountException(string account) : PostingException("unknown_account", $"Account {account} is not in the chart");

public static class PostingProblems
{
    public static string Explain(string code) => code.Split(':')[0] switch
    {
        "reference_missing" => "Every entry needs a reference.",
        "needs_two_lines" => "An entry has at least a debit and a credit line.",
        "non_positive_amount" => "Line amounts are positive; the side carries the direction.",
        "unknown_account" => "The account is not part of the chart.",
        "unbalanced" => "Debits and credits differ.",
        "period_closed" => "The accounting period no longer accepts postings.",
        _ => "Unknown problem."
    };
}
