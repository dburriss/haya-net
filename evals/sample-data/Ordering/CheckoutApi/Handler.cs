namespace Shop.Ordering.CheckoutApi;

/// <summary>Runs the fraud check, then takes the payment.</summary>
public class CheckoutHandler(IPaymentPort payments, FraudCheckClient fraud)
{
    private readonly FraudPolicy _policy = new();

    public async Task<(CheckoutResult? Stop, string? PaymentReference)> Run(CheckoutRequest request)
    {
        if (_policy.NeedsScoring(request.AmountCents))
        {
            var reply = await fraud.ScoreOrder(new FraudCheckRequest { BasketId = request.BasketId, AmountCents = request.AmountCents });
            switch (_policy.Judge(reply.Score))
            {
                case FraudVerdict.Decline: return (CheckoutResult.Declined("Declined by fraud screening"), null);
                case FraudVerdict.Challenge: return (CheckoutResult.StepUp(), null);
            }
        }

        var outcome = await payments.Charge(request);
        return outcome.Authorised
            ? (null, outcome.Reference)
            : (CheckoutResult.Declined(outcome.FailureCode ?? "payment_failed"), null);
    }
}
