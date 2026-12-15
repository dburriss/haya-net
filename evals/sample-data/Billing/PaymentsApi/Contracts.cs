namespace Shop.Billing.PaymentsApi;

/// <summary>Body of POST /payments, as sent by the checkout flow.</summary>
public class PaymentRequest
{
    public string Token { get; init; } = "";
    public long AmountCents { get; init; }
    public string IdempotencyKey { get; init; } = "";
}

/// <summary>Reply to a payment request. `Reference` is the authorisation id to capture later.</summary>
public record PaymentResult(bool Authorised, string? Reference, string? FailureCode)
{
    public static PaymentResult Approved(string reference) => new(true, reference, null);
    public static PaymentResult Declined(string code) => new(false, null, code);

    public PaymentRef? AsPaymentRef() => Reference is null ? null : PaymentRef.Parse(Reference);
}

public class PaymentGatewayRequest
{
    public string OrderId { get; init; } = "";
    public string Token { get; init; } = "";
    public long AmountCents { get; init; }
}

public class PaymentGatewayReply
{
    public bool Approved { get; init; }
    public string? AuthorisationId { get; init; }
    public string? DeclineCode { get; init; }
}

public class VisaRequest
{
    public string Operation { get; init; } = "";
    public string Token { get; init; } = "";
    public string Amount { get; init; } = "0.00";
}

public class VisaReply
{
    public bool Enrolled { get; init; }
    public bool Authenticated { get; init; }
}
