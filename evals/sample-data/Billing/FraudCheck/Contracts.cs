namespace Shop.Billing.FraudCheck;

public class FraudCheckRequest
{
    public string BasketId { get; init; } = "";
    public long AmountCents { get; init; }
}

public class FraudCheckReply
{
    public double Score { get; init; }
}

public class FraudModelRequest
{
    public Dictionary<string, double> Features { get; init; } = new();
}

public class FraudModelReply
{
    public double Probability { get; init; }
}
