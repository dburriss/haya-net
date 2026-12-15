using Confluent.Kafka;
using Haya;
using Npgsql;

[assembly: App(
    Name = "OrderReadModel",
    Description = "Query-friendly view of orders",
    System = "Ordering",
    Repository = "shop/orderreadmodel",
    Owner = "Ordering team",
    Technology = ".NET 10",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "event-driven", "cqrs" })]

namespace Shop.Ordering.OrderReadModel;

[Responsibility(Description = "Projects order events into the read model")]
public class OrderReadModel(OrderEventsClient orderEvents, OrdersViewDbClient ordersViewDb)
{
    private readonly OrderProjector _projector = new(new StatusMap());

    /// <summary>Handles one event. Returns false when the event type is not one the read model knows.</summary>
    public async Task<bool> Project(OrderEvent orderEvent)
    {
        var row = _projector.ToRow(orderEvent);
        if (row is null) return false;
        await ordersViewDb.ProjectOrders(row);
        return true;
    }

    public async Task<int> RunOnce()
    {
        var handled = 0;
        var polled = await orderEvents.ConsumeOrders(new OrderEventsRequest());
        if (polled is null) return handled;

        var parsed = EventParser.Parse(polled.Message.Value, polled.Offset);
        if (parsed is not null && await Project(parsed)) handled++;

        // The offset is committed only after the row is written, so a crash replays the event instead of losing it.
        orderEvents.Commit(polled);
        return handled;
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
    private bool _subscribed;

    public Task<ConsumeResult<string, string>?> ConsumeOrders(OrderEventsRequest request)
    {
        if (!_subscribed)
        {
            consumer.Subscribe(request.Topic);
            _subscribed = true;
        }
        return Task.FromResult(consumer.Consume(request.Wait));
    }

    public void Commit(ConsumeResult<string, string> result) => consumer.Commit(result);
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Project orders",
    Description = "Store for the order read model",
    Name = "OrdersViewDb",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/ordersviewdb",
    Owner = "Ordering team")]
public class OrdersViewDbClient(NpgsqlDataSource dataSource)
{
    // A replayed or late event must not overwrite newer state, so the update only applies to a higher offset.
    private const string Upsert = """
        insert into order_summaries (order_id, customer_id, status, line_count, total_cents, last_event_at, last_event_offset)
        values (@id, @customer, @status, @lines, @total, @at, @offset)
        on conflict (order_id) do update set status = excluded.status, total_cents = excluded.total_cents,
          last_event_at = excluded.last_event_at, last_event_offset = excluded.last_event_offset
        where order_summaries.last_event_offset < excluded.last_event_offset
        """;

    public async Task ProjectOrders(OrdersViewDbRequest request)
    {
        var cmd = dataSource.CreateCommand(Upsert);
        cmd.Parameters.Add(new NpgsqlParameter("id", request.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("customer", request.CustomerId));
        cmd.Parameters.Add(new NpgsqlParameter("status", request.Status));
        cmd.Parameters.Add(new NpgsqlParameter("lines", request.LineCount));
        cmd.Parameters.Add(new NpgsqlParameter("total", request.TotalCents));
        cmd.Parameters.Add(new NpgsqlParameter("at", request.At));
        cmd.Parameters.Add(new NpgsqlParameter("offset", request.Offset));
        await cmd.ExecuteNonQueryAsync();
    }
}
