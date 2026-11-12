namespace Shop.Billing.FraudCheck;

public enum Decision
{
    Allow,
    Review,
    Decline
}

/// <summary>Turns a score into what the checkout does with the order.</summary>
public class DecisionPolicy(FraudOptions options)
{
    public Decision Decide(double score)
    {
        if (score >= options.DeclineFrom) return Decision.Decline;
        if (score >= options.ReviewFrom) return Decision.Review;
        return Decision.Allow;
    }

    public bool NeedsPerson(double score) => Decide(score) == Decision.Review;
}
