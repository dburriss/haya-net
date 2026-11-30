using System.Globalization;

namespace Shop.Billing.PaymentGateway;

/// <summary>Chooses which provider handles a payment and translates between the provider formats and ours.</summary>
public class CardRouter(StripeClient stripe, VisaClient visa)
{
    private static readonly TimeSpan HoldFor = TimeSpan.FromDays(6);

    public async Task<Authorisation> Authorise(string orderId, long amountInCents)
    {
        var expires = DateTimeOffset.UtcNow + HoldFor;
        try
        {
            var reply = await stripe.ChargeCard(new StripeRequest
            {
                Operation = "authorise", Reference = orderId, Amount = amountInCents, IdempotencyKey = $"auth-{orderId}"
            });

            // A decline is an answer, only an outage moves the payment to the other provider.
            if (reply.Status != "unavailable")
                return new Authorisation(Networks.Tag(Networks.Stripe, reply.Id), reply.Status == "requires_capture", reply.Code, expires);
        }
        catch (HttpRequestException)
        {
        }

        var viaVisa = await visa.CardNetwork(new VisaRequest { Operation = "authorise", Reference = orderId, Amount = AsMajorUnits(amountInCents) });
        return new Authorisation(Networks.Tag(Networks.Visa, viaVisa.TransactionId), viaVisa.ResponseCode == "00", viaVisa.ResponseCode, expires);
    }

    public async Task<Charge> Capture(string authorisationId)
    {
        var (network, id) = Networks.Split(authorisationId);
        if (network == Networks.Visa)
        {
            var reply = await visa.CardNetwork(new VisaRequest { Operation = "capture", TransactionId = id });
            return new Charge(Networks.Tag(Networks.Visa, reply.TransactionId), reply.Reference, ToCents(reply.Amount), reply.ResponseCode == "00");
        }

        var captured = await stripe.ChargeCard(new StripeRequest { Operation = "capture", PaymentIntentId = id });
        return new Charge(Networks.Tag(Networks.Stripe, captured.Id), captured.Reference, captured.Amount, captured.Status == "succeeded");
    }

    public async Task<Refund> ReverseCharge(string chargeId)
    {
        var (network, id) = Networks.Split(chargeId);
        if (network == Networks.Visa)
        {
            var reply = await visa.CardNetwork(new VisaRequest { Operation = "reverse", TransactionId = id });
            return new Refund(reply.TransactionId, chargeId, reply.ResponseCode == "00");
        }

        var refunded = await stripe.ChargeCard(new StripeRequest { Operation = "refund", PaymentIntentId = id });
        return new Refund(refunded.Id, chargeId, refunded.Status == "succeeded");
    }

    // Visa takes a decimal amount in major units, Stripe takes the minor units.
    private static string AsMajorUnits(long cents) => (cents / 100m).ToString("0.00", CultureInfo.InvariantCulture);

    private static long ToCents(string major) => (long)Math.Round(decimal.Parse(major, CultureInfo.InvariantCulture) * 100m);
}
