namespace Shop.Ordering.CheckoutApi;

public class OrderServiceRequest
{
    public string BasketId { get; init; } = "";
    public string? PaymentReference { get; init; }
}

public class OrderServiceQuote
{
    public long AmountCents { get; init; }
}

public class OrderServiceReply
{
    public string OrderId { get; init; } = "";
}

public class PaymentsApiRequest
{
    public string Token { get; init; } = "";
    public long AmountCents { get; init; }
    public string IdempotencyKey { get; init; } = "";
}

public class PaymentsApiReply
{
    public bool Authorised { get; init; }
    public string? Reference { get; init; }
    public string? FailureCode { get; init; }
}

public class FraudCheckRequest
{
    public string BasketId { get; init; } = "";
    public long AmountCents { get; init; }
}

public class FraudCheckReply
{
    public double Score { get; init; }
}

/// <summary>The port the checkout flow uses to take money; implemented by the payments client.</summary>
public interface IPaymentPort
{
    Task<PaymentOutcome> Charge(CheckoutRequest request);
}
