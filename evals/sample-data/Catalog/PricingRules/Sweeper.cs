using Microsoft.Extensions.Logging;

namespace Shop.Catalog.PricingRules;

/// <summary>Background job: removes rules that ended long ago. Retries a failing store a few times before giving up until the next round.</summary>
public class ExpiredRuleSweeper(IRuleStore store, SweeperOptions options, TimeProvider clock, ILogger<ExpiredRuleSweeper> log, RuleEventLog events)
{
    public async Task Run(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await SweepOnce();
            try
            {
                await Task.Delay(options.Interval, ct);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    public async Task<int> SweepOnce()
    {
        var cutoff = clock.GetUtcNow() - options.ExpiredRetention;
        for (var attempt = 1; attempt <= options.Retries; attempt++)
        {
            try
            {
                var removed = await store.DeleteEndedBefore(cutoff);
                events.Append(new RulesSwept(removed, cutoff, clock.GetUtcNow()));
                return removed;
            }
            catch (IOException ex)
            {
                log.LogError(ex, "Sweep attempt {Attempt} failed", attempt);
                await Task.Delay(TimeSpan.FromSeconds(attempt * attempt));
            }
        }
        return 0;
    }
}
