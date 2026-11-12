using Microsoft.Extensions.Logging;

namespace Shop.Catalog.PricingService;

public delegate Task<IReadOnlyList<PriceRuleDto>> RuleLoader(PricingRulesRequest request);

/// <summary>Loads rules with a few retries, and falls back to the last good set when the rules service stays away.</summary>
public class ResilientRuleSource(RuleLoader load, RuleSourceOptions options, TimeProvider clock, ILogger<ResilientRuleSource> log)
{
    private IReadOnlyList<PriceRuleDto>? _lastGood;
    private DateTimeOffset _lastGoodAt;

    public async Task<IReadOnlyList<PriceRuleDto>> Fetch(DateTimeOffset asOf)
    {
        Exception? last = null;
        var delay = options.FirstBackoff;
        for (var attempt = 1; attempt <= options.Attempts; attempt++)
        {
            try
            {
                var rules = await load(new PricingRulesRequest { AsOf = asOf });
                _lastGood = rules;
                _lastGoodAt = clock.GetUtcNow();
                return rules;
            }
            catch (HttpRequestException ex)
            {
                last = ex;
                log.LogWarning("Rules attempt {Attempt} failed", attempt);
                await Task.Delay(delay);
                delay *= 2;
            }
        }

        if (_lastGood is not null && clock.GetUtcNow() - _lastGoodAt <= options.StaleGrace)
        {
            log.LogWarning("Serving rules loaded at {At}", _lastGoodAt);
            return _lastGood;
        }

        throw new RulesUnavailableException(last);
    }
}
