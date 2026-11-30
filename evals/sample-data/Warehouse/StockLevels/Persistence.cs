using Npgsql;

namespace Shop.Warehouse.StockLevels;

/// <summary>One row of stock_items as the read side sees it.</summary>
public record StockItemRow(string Sku, int OnHand, int Reserved, bool Discontinued, DateTimeOffset UpdatedAt)
{
    public int Free => OnHand - Reserved;
}

public static class StockItemSql
{
    public const string ByBatch = """
        select sku, on_hand, reserved, discontinued, updated_at
        from stock_items
        where sku = any(@skus)
        """;

    public const string TopMovers = """
        select sku
        from stock_movements
        where moved_at > @since
        group by sku
        order by count(*) desc
        limit @take
        """;

    public const string Replica = """
        select sku, on_hand, reserved, false, updated_at
        from stock_items_replica
        where sku = any(@skus)
        """;
}

public interface IStockItemRepository
{
    Task<IReadOnlyList<StockItemRow>> Read(IReadOnlyList<string> skus, CancellationToken ct = default);

    Task<IReadOnlyList<string>> HotSkus(int take, DateTimeOffset since, CancellationToken ct = default);
}

public class StockItemRepository(NpgsqlDataSource dataSource, StockLevelsOptions options) : IStockItemRepository
{
    public async Task<IReadOnlyList<StockItemRow>> Read(IReadOnlyList<string> skus, CancellationToken ct = default)
    {
        var rows = new List<StockItemRow>();
        foreach (var batch in skus.InBatches(options.ReadBatchSize))
        {
            var sql = options.Database.UseReadReplica ? StockItemSql.Replica : StockItemSql.ByBatch;
            var command = dataSource.CreateCommand(sql);
            command.Parameters.Add(new NpgsqlParameter("skus", batch.ToArray()));

            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                rows.Add(new StockItemRow(
                    reader.GetFieldValue<string>(0),
                    reader.GetFieldValue<int>(1),
                    reader.GetFieldValue<int>(2),
                    reader.GetFieldValue<bool>(3),
                    reader.GetFieldValue<DateTimeOffset>(4)));
            }
        }

        return rows;
    }

    public async Task<IReadOnlyList<string>> HotSkus(int take, DateTimeOffset since, CancellationToken ct = default)
    {
        var command = dataSource.CreateCommand(StockItemSql.TopMovers);
        command.Parameters.Add(new NpgsqlParameter("since", since));
        command.Parameters.Add(new NpgsqlParameter("take", take));

        var skus = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
            skus.Add(reader.GetFieldValue<string>(0));
        return skus;
    }
}
