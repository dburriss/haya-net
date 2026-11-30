namespace Shop.Billing.PaymentGateway;

/// <summary>Estimates what a provider will take for a charge, so finance can compare it with the settlement file.</summary>
public class FeeCalculator(FeeOptions options)
{
    public long Estimate(long amountInCents, bool international)
    {
        var basisPoints = options.PercentBasisPoints + (international ? options.InternationalSurchargeBasisPoints : 0);
        var variable = (long)Math.Ceiling(amountInCents * basisPoints / 10_000m);
        return variable + options.FixedCents;
    }

    public long Net(long amountInCents, bool international) => amountInCents - Estimate(amountInCents, international);
}
