using Haya;
using Npgsql;

[assembly: Haya.System("Warehouse",
    Description = "Holds stock and picks and packs orders for shipping",
    Owner = "Warehouse team")]

[assembly: App(
    Name = "StockLevels",
    Description = "Reports what is in stock",
    System = "Warehouse",
    Repository = "shop/stocklevels",
    Owner = "Warehouse team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "inventory" })]

namespace Shop.Warehouse.StockLevels;

[Responsibility(Description = "Reports stock levels")]
public class StockLevels(StockDbClient stockDb)
{
    private readonly StockLevelCache _cache = new();

    public async Task<StockLevelsReply> Report(StockLevelsRequest request)
    {
        var problem = StockLevelsValidator.Validate(request);
        if (problem is not null) throw new ArgumentException(problem);

        var now = DateTimeOffset.UtcNow;
        var skus = request.Skus
            .Select(sku => sku.Trim())
            .Where(sku => sku.Length > 0)
            .Distinct()
            .ToList();

        var missing = skus.Where(sku => !_cache.TryGet(sku, now, out _)).ToList();
        if (missing.Count > 0)
        {
            var fresh = await stockDb.ReadAvailable(missing);
            foreach (var sku in missing)
                _cache.Put(sku, fresh.GetValueOrDefault(sku), now);
        }

        var lines = skus.Select(sku =>
        {
            _cache.TryGet(sku, now, out var available);
            return new StockLevelLine(sku, available, StockLevelPolicy.StatusFor(available));
        }).ToList();

        return new StockLevelsReply { Lines = lines, AsOf = now };
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Read stock",
    Description = "Store for stock",
    Name = "StockDb",
    System = "Warehouse",
    Relationship = Relationship.Internal,
    Repository = "shop/stockdb",
    Owner = "Warehouse team")]
public class StockDbClient(NpgsqlDataSource dataSource)
{
    public async Task<Dictionary<string, int>> ReadAvailable(IReadOnlyList<string> skus)
    {
        var command = dataSource.CreateCommand(StockLevelQueries.Available);
        command.Parameters.Add(new NpgsqlParameter("skus", skus.ToArray()));

        await using var reader = await command.ExecuteReaderAsync();
        var result = new Dictionary<string, int>();
        while (await reader.ReadAsync())
            result[reader.GetFieldValue<string>(0)] = reader.GetFieldValue<int>(1);
        return result;
    }
}
