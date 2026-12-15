using System.Net.Http.Json;
using Confluent.Kafka;
using Haya;
using Npgsql;

[assembly: App(
    Name = "ShipmentApi",
    Description = "Creates and tracks shipments",
    System = "Shipping",
    Repository = "shop/shipmentapi",
    Owner = "Shipping team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "shipping", "customer-facing" })]

[assembly: Haya.System("Shipping",
    Description = "Books carriers and tracks parcels from the warehouse to the customer",
    Owner = "Shipping team")]

namespace Shop.Shipping.ShipmentApi;

[Responsibility(Description = "Creates a shipment for each order")]
public class ShipmentApi(ShipmentDbClient shipmentDb, CarrierGatewayClient carriers, OrderEventsClient orderEvents)
{
    public async Task<ShipmentReply> CreateShipment(CreateShipmentRequest request)
    {
        var problem = ShipmentValidator.Validate(request);
        if (problem is not null) return ShipmentReply.Rejected(problem);

        // Storefront and the order event can both ask for the same order; the second one gets the first shipment back.
        var existing = await shipmentDb.FindByOrder(request.OrderId);
        if (existing is not null) return ShipmentReply.Ok(existing.Id, null);

        var collection = DispatchCalendar.CollectionFor(DateTimeOffset.UtcNow);
        var booking = await carriers.Book(new CarrierBookingRequest(
            request.OrderId,
            Parcel.BillableWeightKg(request.WeightGrams),
            request.Destination));

        var shipment = new Shipment(Guid.NewGuid(), request.OrderId, ShipmentStatus.Booked,
            booking.Carrier, booking.TrackingNumber, request.WeightGrams);
        await shipmentDb.Insert(shipment);
        return ShipmentReply.Ok(shipment.Id, collection);
    }

    public async Task<ShipmentReply> ConfirmPicked(PickedConfirmation confirmation)
    {
        if (confirmation.Lines.Count == 0) return ShipmentReply.Rejected("Nothing was picked");

        var shipment = await shipmentDb.FindByOrder(confirmation.OrderId);
        if (shipment is null) return ShipmentReply.Rejected($"No shipment for order {confirmation.OrderId}");

        await shipmentDb.SetStatus(shipment.Id, ShipmentStatus.Ready);
        return ShipmentReply.Ok(shipment.Id, null);
    }

    public async Task<ShipmentReply?> ProcessNextOrderEvent()
    {
        var placed = orderEvents.Poll();
        if (placed is null) return null;

        return await CreateShipment(new CreateShipmentRequest(placed.OrderId, placed.WeightGrams, placed.Destination));
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Persist shipments",
    Description = "Store for shipments",
    Name = "ShipmentDb",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/shipmentdb",
    Owner = "Shipping team")]
public class ShipmentDbClient(NpgsqlDataSource dataSource)
{
    public async Task Insert(Shipment shipment)
    {
        var command = dataSource.CreateCommand(ShipmentQueries.Insert);
        command.Parameters.Add(new NpgsqlParameter("id", shipment.Id));
        command.Parameters.Add(new NpgsqlParameter("order_id", shipment.OrderId));
        command.Parameters.Add(new NpgsqlParameter("status", shipment.Status.ToString()));
        command.Parameters.Add(new NpgsqlParameter("carrier", shipment.Carrier));
        command.Parameters.Add(new NpgsqlParameter("tracking_number", shipment.TrackingNumber));
        command.Parameters.Add(new NpgsqlParameter("weight_grams", shipment.WeightGrams));
        await command.ExecuteNonQueryAsync();
    }

    public async Task<Shipment?> FindByOrder(string orderId)
    {
        var command = dataSource.CreateCommand(ShipmentQueries.ByOrder);
        command.Parameters.Add(new NpgsqlParameter("order_id", orderId));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new Shipment(
            reader.GetFieldValue<Guid>(0),
            orderId,
            Enum.Parse<ShipmentStatus>(reader.GetFieldValue<string>(1)),
            reader.IsDBNull(2) ? "" : reader.GetFieldValue<string>(2),
            reader.IsDBNull(3) ? "" : reader.GetFieldValue<string>(3),
            reader.GetFieldValue<int>(4));
    }

    public async Task SetStatus(Guid id, ShipmentStatus status)
    {
        var command = dataSource.CreateCommand(ShipmentQueries.SetStatus);
        command.Parameters.Add(new NpgsqlParameter("id", id));
        command.Parameters.Add(new NpgsqlParameter("status", status.ToString()));
        await command.ExecuteNonQueryAsync();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Book carrier",
    Description = "Books parcels with carriers",
    Name = "CarrierGateway",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/carriergateway",
    Owner = "Shipping team")]
public class CarrierGatewayClient(HttpClient http)
{
    public async Task<CarrierBookingReply> Book(CarrierBookingRequest request)
    {
        var response = await http.PostAsJsonAsync("bookings", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CarrierBookingReply>()
               ?? throw new InvalidOperationException("Empty booking reply");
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
    Owner = "Ordering team",
    Responsibilities = new[] { "Carries order lifecycle events" })]
public class OrderEventsClient(IConsumer<string, string> consumer)
{
    private const string Topic = "ordering.order-events.v1";
    private bool _subscribed;

    // An event that cannot be read is committed like any other and skipped. Retrying it would block the partition.
    public OrderPlacedEvent? Poll()
    {
        if (!_subscribed)
        {
            consumer.Subscribe(Topic);
            _subscribed = true;
        }

        var result = consumer.Consume(TimeSpan.FromMilliseconds(500));
        if (result is null) return null;

        consumer.Commit(result);
        return OrderPlacedParser.TryParse(result.Message.Value);
    }
}
