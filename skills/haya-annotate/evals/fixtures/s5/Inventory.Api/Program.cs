using Haya;

namespace Inventory.Api;

public class Program
{
    public static void Main() { }
}

public class StockController(ReservationService reservations, StockRepository stock)
{
    // GET /stock/{sku} and POST /reservations: called by the warehouse admin UI and by the Sync worker
    public Task<int> Get(string sku) => stock.Level(sku);

    public Task<bool> Reserve(string sku, int qty) => reservations.Reserve(sku, qty);
}

public class ReservationService(StockRepository stock, PricingClient pricing)
{
    public async Task<bool> Reserve(string sku, int qty)
    {
        var price = await pricing.Quote(sku);
        return await stock.Take(sku, qty) && price > 0;
    }
}

public class StockRepository
{
    // Postgres database "inventory-db" at postgres.internal:5432
    public Task<int> Level(string sku) => Task.FromResult(0);

    public Task<bool> Take(string sku, int qty) => Task.FromResult(true);
}

public class PricingClient
{
    // HTTP client for the Pricing service: GET https://pricing.internal/quotes/{sku}
    public Task<decimal> Quote(string sku) => Task.FromResult(1m);
}

public class ReorderPolicy
{
    // Reorders stock when the level drops below 10% of the 30-day average. A core business rule.
    public bool ShouldReorder(int level, int average30Days) => level * 10 < average30Days;
}
