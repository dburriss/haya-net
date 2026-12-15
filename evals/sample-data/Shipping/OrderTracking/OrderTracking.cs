using System.Net.Http.Json;
using Haya;
using Npgsql;

[assembly: App(
    Name = "OrderTracking",
    Description = "Tells customers where their parcel is",
    System = "Shipping",
    Repository = "shop/ordertracking",
    Owner = "Shipping team",
    Technology = ".NET 10",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "shipping", "customer-facing" })]

namespace Shop.Shipping.OrderTracking;

[Responsibility(Description = "Answers tracking requests")]
public class OrderTracking(ShipmentDbClient shipmentDb, CarrierGatewayClient carriers)
{
    public async Task<TrackingReply> Track(string orderId, DateTimeOffset now)
    {
        var shipment = await shipmentDb.FindByOrder(orderId);
        if (shipment is null) return TrackingReply.NotFound(orderId);

        var today = DateOnly.FromDateTime(now.UtcDateTime);
        if (!TrackingPolicy.PollDue(shipment.PolledAt, now))
            return TrackingReply.From(shipment, today, isStale: false);

        try
        {
            var scans = await carriers.Poll(shipment.TrackingNumber);
            var last = scans.OrderBy(s => s.At).LastOrDefault();
            var status = TrackingPolicy.StatusFor(last?.Code);
            var lastScan = last?.Description ?? "Label created";

            await shipmentDb.SaveScan(shipment.Id, status, lastScan, now);
            return TrackingReply.From(shipment with { Status = status, LastScan = lastScan }, today, isStale: false);
        }
        catch (TimeoutException)
        {
            return TrackingReply.From(shipment, today, isStale: true);
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "PostgreSQL",
    Protocol = "PostgreSQL",
    DataDescription = "Read status",
    Description = "Store for shipments",
    Name = "ShipmentDb",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/shipmentdb",
    Owner = "Shipping team")]
public class ShipmentDbClient(NpgsqlDataSource dataSource)
{
    public async Task<Shipment?> FindByOrder(string orderId)
    {
        var command = dataSource.CreateCommand(TrackingQueries.ByOrder);
        command.Parameters.Add(new NpgsqlParameter("order_id", orderId));

        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;

        return new Shipment(
            reader.GetFieldValue<Guid>(0),
            reader.GetFieldValue<string>(1),
            reader.GetFieldValue<string>(2),
            reader.IsDBNull(3) ? "" : reader.GetFieldValue<string>(3),
            reader.IsDBNull(4) ? null : reader.GetFieldValue<DateTimeOffset>(4),
            reader.IsDBNull(5) ? null : reader.GetFieldValue<string>(5));
    }

    public async Task SaveScan(Guid id, string status, string lastScan, DateTimeOffset polledAt)
    {
        var command = dataSource.CreateCommand(TrackingQueries.SaveScan);
        command.Parameters.Add(new NpgsqlParameter("id", id));
        command.Parameters.Add(new NpgsqlParameter("status", status));
        command.Parameters.Add(new NpgsqlParameter("last_scan", lastScan));
        command.Parameters.Add(new NpgsqlParameter("polled_at", polledAt));
        await command.ExecuteNonQueryAsync();
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = ".NET 10",
    Protocol = "HTTPS",
    DataDescription = "Poll tracking",
    Description = "Books parcels with carriers",
    Name = "CarrierGateway",
    System = "Shipping",
    Relationship = Relationship.Internal,
    Repository = "shop/carriergateway",
    Owner = "Shipping team")]
public class CarrierGatewayClient(HttpClient http)
{
    // A carrier that has not answered in this time is treated as unavailable; the last stored status is returned instead.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(4);

    public async Task<List<CarrierScan>> Poll(string trackingNumber)
    {
        using var cts = new CancellationTokenSource(Patience);
        try
        {
            var reply = await http.GetFromJsonAsync<CarrierScanReply>(
                $"tracking/{Uri.EscapeDataString(trackingNumber)}", cts.Token);
            return reply?.Scans ?? new List<CarrierScan>();
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("Carrier did not answer in time");
        }
    }
}
