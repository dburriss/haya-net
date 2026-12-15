using Confluent.Kafka;
using Google.Cloud.BigQuery.V2;
using Haya;

[assembly: App(
    Name = "EventCollector",
    Description = "Collects business events for analysis",
    System = "Analytics",
    Repository = "shop/eventcollector",
    Owner = "Analytics team",
    Technology = ".NET 10",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "3",
    Tags = new[] { "analytics", "event-driven" })]

namespace Shop.Analytics.EventCollector;

[Responsibility(Description = "Writes order and catalogue events to the warehouse")]
public class EventCollector(OrderEventsClient orderEvents, CatalogEventsClient catalogEvents, DataWarehouseClient warehouse)
{
    // Each topic is read in batches of at most this many messages, and one batch is one warehouse write.
    private const int ChunkSize = 500;

    public async Task<CollectionReport> CollectOnce(CancellationToken ct)
    {
        var report = new CollectionReport();

        var orders = orderEvents.ReadBatch(ChunkSize);
        var orderRows = new List<IDictionary<string, object?>>();
        foreach (var message in orders)
        {
            var parsed = EventParser.ParseOrderEvent(message.Message.Value);
            if (parsed is null)
            {
                await warehouse.Park(message.Topic, message.Offset, message.Message.Value, ct);
                report.Parked++;
                continue;
            }
            orderRows.Add(EventRow.FromOrder(parsed));
        }

        var catalog = catalogEvents.ReadBatch(ChunkSize);
        var catalogRows = new List<IDictionary<string, object?>>();
        foreach (var message in catalog)
        {
            var parsed = EventParser.ParseCatalogChange(message.Message.Value);
            if (parsed is null)
            {
                await warehouse.Park(message.Topic, message.Offset, message.Message.Value, ct);
                report.Parked++;
                continue;
            }
            catalogRows.Add(EventRow.FromCatalog(parsed));
        }

        await warehouse.InsertEvents(orderRows.Concat(catalogRows).ToList(), ct);
        report.Written = orderRows.Count + catalogRows.Count;

        // Offsets move only after the rows are stored: a crash replays the batch rather than losing it.
        if (orders.Count > 0)
            orderEvents.Commit(orders[^1]);
        if (catalog.Count > 0)
            catalogEvents.Commit(catalog[^1]);

        return report;
    }
}

[Collaborator(
    Interaction = Interaction.Consumes,
    Technology = "Kafka",
    Protocol = "Kafka",
    DataDescription = "Consume orders",
    Description = "Stream of order lifecycle events",
    Name = "OrderEvents",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/orderevents",
    Owner = "Ordering team")]
public class OrderEventsClient(IConsumer<string, string> consumer)
{
    private const string Topic = "ordering.order-events.v1";
    private bool _subscribed;

    public IReadOnlyList<ConsumeResult<string, string>> ReadBatch(int maxMessages)
    {
        if (!_subscribed)
        {
            consumer.Subscribe(Topic);
            _subscribed = true;
        }

        var batch = new List<ConsumeResult<string, string>>();
        while (batch.Count < maxMessages && consumer.Consume(TimeSpan.FromSeconds(2)) is { } next)
            batch.Add(next);
        return batch;
    }

    public void Commit(ConsumeResult<string, string> last) => consumer.Commit(last);
}

[Collaborator(
    Interaction = Interaction.Consumes,
    Technology = "Kafka",
    Protocol = "Kafka",
    DataDescription = "Consume changes",
    Description = "Stream of product changes",
    Name = "CatalogEvents",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/catalogevents",
    Owner = "Catalog team")]
public class CatalogEventsClient(IConsumer<string, string> consumer)
{
    private const string Topic = "catalog.product-changes.v1";
    private bool _subscribed;

    public IReadOnlyList<ConsumeResult<string, string>> ReadBatch(int maxMessages)
    {
        if (!_subscribed)
        {
            consumer.Subscribe(Topic);
            _subscribed = true;
        }

        var batch = new List<ConsumeResult<string, string>>();
        while (batch.Count < maxMessages && consumer.Consume(TimeSpan.FromSeconds(2)) is { } next)
            batch.Add(next);
        return batch;
    }

    public void Commit(ConsumeResult<string, string> last) => consumer.Commit(last);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "BigQuery",
    Protocol = "Parquet",
    DataDescription = "Write events",
    Description = "Store for analytics data",
    Name = "DataWarehouse",
    System = "Analytics",
    Relationship = Relationship.Internal,
    Repository = "shop/datawarehouse",
    Owner = "Analytics team")]
public class DataWarehouseClient(BigQueryClient bigQuery)
{
    private const string Dataset = "analytics";

    public Task InsertEvents(IReadOnlyList<IDictionary<string, object?>> rows, CancellationToken ct) =>
        rows.Count == 0
            ? Task.CompletedTask
            : bigQuery.InsertRowsAsync(Dataset, "events", rows, ct);

    // Messages that cannot be read are kept with their topic and offset so they can be replayed by hand.
    public Task Park(string topic, long offset, string payload, CancellationToken ct) =>
        bigQuery.InsertRowsAsync(Dataset, "dead_letters",
            [new Dictionary<string, object?> { ["topic"] = topic, ["offset"] = offset, ["payload"] = payload }],
            ct);
}
