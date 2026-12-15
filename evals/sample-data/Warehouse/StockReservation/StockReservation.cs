using Haya;
using Npgsql;

[assembly: App(
    Name = "StockReservation",
    Description = "Holds stock for orders",
    System = "Warehouse",
    Repository = "shop/stockreservation",
    Owner = "Warehouse team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "inventory", "event-driven" })]

namespace Shop.Warehouse.StockReservation;

[Responsibility(Description = "Reserves and releases stock")]
public class StockReservation(StockDbClient stockDb)
{
    public async Task<StockReservationReply> Reserve(StockReservationRequest request)
    {
        var lines = ReservationRules.Normalise(request.Quantities);
        if (lines.Count == 0)
            return new StockReservationReply { Reserved = false };

        var available = await stockDb.ReadAvailable(lines.Keys, request.OrderId);
        var shortSkus = lines
            .Where(line => available.GetValueOrDefault(line.Key) < line.Value)
            .Select(line => line.Key)
            .OrderBy(sku => sku, StringComparer.Ordinal)
            .ToList();
        if (shortSkus.Count > 0)
            return new StockReservationReply { Reserved = false, ShortSkus = shortSkus };

        // A repeated request replaces the order's earlier hold instead of adding to it.
        await stockDb.ReleaseOrder(request.OrderId);
        var expiresAt = DateTimeOffset.UtcNow + ReservationRules.HoldFor(request.HoldMinutes);
        foreach (var line in lines)
            await stockDb.Hold(request.OrderId, line.Key, line.Value, expiresAt);

        return new StockReservationReply { Reserved = true };
    }

    public async Task<StockReservationReply> Release(StockReservationRequest request)
    {
        await stockDb.ReleaseOrder(request.OrderId);
        return new StockReservationReply { Reserved = false };
    }

    public Task<int> SweepExpired() => stockDb.ReleaseExpired(DateTimeOffset.UtcNow);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Hold stock",
    Description = "Store for stock",
    Name = "StockDb",
    System = "Warehouse",
    Relationship = Relationship.Internal,
    Repository = "shop/stockdb",
    Owner = "Warehouse team")]
public class StockDbClient(NpgsqlDataSource dataSource)
{
    public async Task<Dictionary<string, int>> ReadAvailable(IEnumerable<string> skus, string orderId)
    {
        var command = dataSource.CreateCommand(StockQueries.Available);
        command.Parameters.Add(new NpgsqlParameter("skus", skus.ToArray()));
        command.Parameters.Add(new NpgsqlParameter("order_id", orderId));

        await using var reader = await command.ExecuteReaderAsync();
        var result = new Dictionary<string, int>();
        while (await reader.ReadAsync())
            result[reader.GetFieldValue<string>(0)] = reader.GetFieldValue<int>(1);
        return result;
    }

    public Task Hold(string orderId, string sku, int quantity, DateTimeOffset expiresAt) =>
        Execute(StockQueries.Hold,
            new NpgsqlParameter("order_id", orderId),
            new NpgsqlParameter("sku", sku),
            new NpgsqlParameter("quantity", quantity),
            new NpgsqlParameter("expires_at", expiresAt));

    public Task ReleaseOrder(string orderId) =>
        Execute(StockQueries.ReleaseOrder, new NpgsqlParameter("order_id", orderId));

    public Task<int> ReleaseExpired(DateTimeOffset now) =>
        Execute(StockQueries.ReleaseExpired, new NpgsqlParameter("now", now));

    private async Task<int> Execute(string sql, params NpgsqlParameter[] parameters)
    {
        var command = dataSource.CreateCommand(sql);
        command.Parameters.AddRange(parameters);
        return await command.ExecuteNonQueryAsync();
    }
}
