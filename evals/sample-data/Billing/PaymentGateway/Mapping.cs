namespace Shop.Billing.PaymentGateway;

/// <summary>Row shape in the finance export (one line per charge).</summary>
public record ChargeSnapshot(string ChargeRef, string OrderId, string Amount, string Network, string Status, DateTimeOffset UpdatedAt);

/// <summary>What the back office shows for a charge.</summary>
public record ChargeSummary(string ChargeRef, string Amount, string Status);

/// <summary>Public view of an authorisation, as returned to callers.</summary>
public record AuthorisationView(string Id, bool Approved, string? DeclineCode, DateTimeOffset ExpiresAt);

public static class ChargeMapper
{
    public static ChargeSnapshot ToSnapshot(ChargeRow row) =>
        new(row.ChargeRef, row.OrderId, (row.AmountCents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
            row.Network, row.Status.ToString(), row.UpdatedAt);

    public static ChargeSummary ToSummary(ChargeRow row) =>
        new(row.ChargeRef, $"{row.AmountCents / 100m:0.00}", row.Status.ToString());

    public static AuthorisationView ToView(Authorisation authorisation) =>
        new(authorisation.Id, authorisation.Approved, authorisation.DeclineCode, authorisation.ExpiresAt);

    public static ChargeRow FromCharge(Charge charge, DateTimeOffset now) =>
        new(charge.Id, charge.OrderId, charge.AmountCents, Networks.Split(charge.Id).Network,
            charge.Succeeded ? ChargeStatus.Captured : ChargeStatus.Authorised, now);
}
