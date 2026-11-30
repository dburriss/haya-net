namespace Shop.Catalog.PricingRules;

public record StoreHealth(bool Reachable, int RuleCount, TimeSpan Latency);

public class StoreProbe(IRuleStore store, TimeProvider clock)
{
    public async Task<StoreHealth> Check()
    {
        var started = clock.GetTimestamp();
        try
        {
            var all = await store.LoadAll();
            return new StoreHealth(true, all.Count, clock.GetElapsedTime(started));
        }
        catch (IOException)
        {
            return new StoreHealth(false, 0, clock.GetElapsedTime(started));
        }
    }
}
