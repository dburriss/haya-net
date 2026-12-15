using System.Net.Http.Json;
using System.Text.Json;
using Confluent.Kafka;
using Grpc.Net.Client;
using Haya;
using Npgsql;

[assembly: App(
    Name = "OrderService",
    Description = "Owns the lifecycle of an order",
    System = "Ordering",
    Repository = "shop/orderservice",
    Owner = "Ordering team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "orders", "event-driven" })]

namespace Shop.Ordering.OrderService;

[Responsibility(Description = "Creates and updates orders", Tags = new[] { "saga" })]
[Responsibility(Description = "Announces order events")]
[Responsibility(Description = "Reserves stock for an order")]
public class OrderService(
    OrdersDbClient ordersDb,
    OrderEventsClient orderEvents,
    IStockReservations stockReservations,
    PricingCalculator pricing)
{
    public async Task<Order> PlaceOrder(Basket basket)
    {
        if (basket.Lines.Count == 0) throw new ArgumentException("A basket without lines cannot become an order");

        var orderId = Guid.NewGuid().ToString();
        if (!await stockReservations.Hold(orderId, basket.Lines))
            throw new InvalidOperationException("Not enough stock for this basket");

        var lines = await pricing.Price(basket);
        var order = new Order(orderId, basket.CustomerId, basket.Currency, OrderStatus.Placed, lines, PricingCalculator.Total(lines), 0);

        var stored = await ordersDb.PersistOrders(new OrdersDbRequest { Order = order, RequestKey = $"basket-{basket.Id}" });
        if (stored.Id != order.Id)
        {
            // This basket was already turned into an order by an earlier attempt.
            await stockReservations.Release(orderId);
            return stored;
        }

        await orderEvents.PublishOrderPlaced(new OrderEventsRequest
        {
            Type = "OrderPlaced",
            OrderId = order.Id,
            Body = JsonSerializer.Serialize(new { order.CustomerId, order.Total, order.Currency })
        });
        return order;
    }

    public async Task CancelOrder(string orderId)
    {
        var order = await ordersDb.Find(orderId) ?? throw new KeyNotFoundException($"No order {orderId}");
        var next = OrderStateMachine.Cancel(order.Status);

        await ordersDb.PersistOrders(new OrdersDbRequest { OrderId = orderId, NewStatus = next, ExpectedVersion = order.Version });
        await stockReservations.Release(orderId);
        await orderEvents.PublishOrderPlaced(new OrderEventsRequest { Type = "OrderCancelled", OrderId = orderId });
    }

    public async Task ChangeDeliveryAddress(string orderId, Address address)
    {
        if (!address.IsComplete()) throw new ArgumentException("The delivery address is incomplete", nameof(address));

        var order = await ordersDb.Find(orderId) ?? throw new KeyNotFoundException($"No order {orderId}");
        if (!OrderStateMachine.CanCancel(order.Status)) throw new InvalidOperationException("The order has already left the warehouse");

        await orderEvents.PublishOrderPlaced(new OrderEventsRequest
        {
            Type = "OrderAddressChanged",
            OrderId = orderId,
            Body = JsonSerializer.Serialize(new { Address = address.OneLine() })
        });
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Persist orders",
    Description = "Store for orders",
    Name = "OrdersDb",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/ordersdb",
    Owner = "Ordering team")]
public class OrdersDbClient(NpgsqlDataSource dataSource)
{
    public async Task<Order> PersistOrders(OrdersDbRequest request)
    {
        if (request.Order is { } order) return await Insert(order, request.RequestKey);
        return await UpdateStatus(request.OrderId!, request.NewStatus!.Value, request.ExpectedVersion);
    }

    public async Task<Order?> Find(string orderId)
    {
        var cmd = dataSource.CreateCommand("select id, customer_id, currency, status, total_cents, version from orders where id = @id");
        cmd.Parameters.Add(new NpgsqlParameter("id", orderId));
        await using var reader = await ExecuteReader(cmd);
        return await reader.ReadAsync() ? OrderRowMapper.Read(reader) : null;
    }

    // The request key has a unique constraint: a second attempt for the same basket gets the first order back.
    private async Task<Order> Insert(Order order, string requestKey)
    {
        var cmd = dataSource.CreateCommand("insert into order_requests (request_key, order_id) values (@key, @id) on conflict (request_key) do nothing returning order_id");
        cmd.Parameters.Add(new NpgsqlParameter("key", requestKey));
        cmd.Parameters.Add(new NpgsqlParameter("id", order.Id));
        var inserted = await cmd.ExecuteScalarAsync();
        if (inserted is null)
        {
            var existing = dataSource.CreateCommand("select order_id from order_requests where request_key = @key");
            existing.Parameters.Add(new NpgsqlParameter("key", requestKey));
            return await Find((string)(await existing.ExecuteScalarAsync())!) ?? order;
        }

        var insert = dataSource.CreateCommand("insert into orders (id, customer_id, status, currency, total_cents, placed_at) values (@id, @customer, @status, @currency, @total, now())");
        foreach (var p in OrderRowMapper.Parameters(order)) insert.Parameters.Add(p);
        await insert.ExecuteNonQueryAsync();
        return order;
    }

    private async Task<Order> UpdateStatus(string orderId, OrderStatus status, int expectedVersion)
    {
        var cmd = dataSource.CreateCommand("update orders set status = @status, version = version + 1 where id = @id and version = @version");
        cmd.Parameters.Add(new NpgsqlParameter("status", status.ToString()));
        cmd.Parameters.Add(new NpgsqlParameter("id", orderId));
        cmd.Parameters.Add(new NpgsqlParameter("version", expectedVersion));
        if (await cmd.ExecuteNonQueryAsync() == 0)
            throw new InvalidOperationException($"Order {orderId} was changed by someone else");
        return await Find(orderId) ?? throw new KeyNotFoundException(orderId);
    }

    private static Task<NpgsqlDataReader> ExecuteReader(NpgsqlCommand cmd) => cmd.ExecuteReaderAsync();
}

[Collaborator(
    Direction = Direction.Downstream,
    Interaction = Interaction.Publishes,
    Technology = "Kafka",
    Protocol = "Kafka",
    DataDescription = "Publish OrderPlaced",
    Description = "Stream of order lifecycle events",
    Name = "OrderEvents",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Repository = "shop/orderevents",
    Owner = "Ordering team",
    Responsibilities = new[] { "Carries order lifecycle events" })]
public class OrderEventsClient(IProducer<string, string> producer)
{
    private const string Topic = "ordering.order-events.v1";

    // The order id is the message key, so all events of one order land on one partition, in order.
    public Task PublishOrderPlaced(OrderEventsRequest request) =>
        producer.ProduceAsync(Topic, new Message<string, string> { Key = request.OrderId, Value = JsonSerializer.Serialize(new { request.Type, request.OrderId, request.Body }) });
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "gRPC",
    DataDescription = "Reserve stock",
    Description = "Holds stock for orders",
    Name = "StockReservation",
    System = "Warehouse",
    Relationship = Relationship.Internal,
    Repository = "shop/stockreservation",
    Owner = "Warehouse team",
    Responsibilities = new[] { "Reserves and releases stock" })]
public class StockReservationClient(GrpcChannel channel) : IStockReservations
{
    private const int HoldMinutes = 15;

    public async Task<bool> Hold(string orderId, IReadOnlyList<BasketLine> lines)
    {
        var reply = await ReserveStock(new StockReservationRequest
        {
            OrderId = orderId,
            Quantities = lines.GroupBy(l => l.Sku).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity)),
            HoldMinutes = HoldMinutes
        });
        return reply.Reserved;
    }

    public Task Release(string orderId) =>
        channel.UnaryAsync<StockReservationRequest, StockReservationReply>("warehouse.Stock/Release", new StockReservationRequest { OrderId = orderId }, TimeSpan.FromSeconds(2));

    public Task<StockReservationReply> ReserveStock(StockReservationRequest request) =>
        channel.UnaryAsync<StockReservationRequest, StockReservationReply>("warehouse.Stock/Reserve", request, TimeSpan.FromSeconds(2));
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "Java",
    Protocol = "HTTPS",
    DataDescription = "Calculate tax",
    Description = "Third-party tax calculation wrapper",
    Name = "TaxEngine",
    System = "Ordering",
    Relationship = Relationship.Internal)]
public class TaxEngineClient(HttpClient http)
{
    public async Task<TaxEngineReply> CalculateTax(TaxEngineRequest request)
    {
        var response = await http.PostAsJsonAsync("tax/rate", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TaxEngineReply>() ?? new TaxEngineReply();
    }
}
