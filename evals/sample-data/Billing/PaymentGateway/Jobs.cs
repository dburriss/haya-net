using System.Globalization;

namespace Shop.Billing.PaymentGateway;

public record SettlementLine(string ChargeRef, long GrossCents, long FeeCents);

public record ReconciliationResult(int Matched, IReadOnlyList<string> Missing, IReadOnlyList<string> Different);

/// <summary>Nightly job: compares the provider settlement file with our own charge rows.</summary>
public class ReconciliationJob(ChargeRepository charges, CardOptions options, ChargeEventLog log)
{
    public static IReadOnlyList<SettlementLine> ParseFile(string csv) =>
        csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Skip(1)
            .Select(line => line.Split(','))
            .Select(p => new SettlementLine(p[0], long.Parse(p[1], CultureInfo.InvariantCulture), long.Parse(p[2], CultureInfo.InvariantCulture)))
            .ToList();

    public bool DueAt(DateTimeOffset now) => now.UtcDateTime.Hour == options.ReconciliationHourUtc;

    public async Task<ReconciliationResult> Run(string orderId, IReadOnlyList<SettlementLine> settlement)
    {
        var ours = (await charges.ForOrderId(orderId)).ToDictionary(c => c.ChargeRef);
        var missing = new List<string>();
        var different = new List<string>();
        var matched = 0;

        foreach (var line in settlement)
        {
            if (!ours.TryGetValue(line.ChargeRef, out var row)) missing.Add(line.ChargeRef);
            else if (row.AmountCents != line.GrossCents) different.Add(line.ChargeRef);
            else matched++;
        }
        return new ReconciliationResult(matched, missing, different);
    }

    public async Task<int> LapseOld(DateTimeOffset now)
    {
        var lapsed = await charges.LapsedBefore(now - TimeSpan.FromDays(options.NetworkHoldDays));
        foreach (var chargeRef in lapsed)
        {
            await charges.SetStatus(chargeRef, ChargeStatus.Lapsed);
            log.Append(new AuthorisationLapsed(chargeRef, now));
        }
        return lapsed.Count;
    }
}
