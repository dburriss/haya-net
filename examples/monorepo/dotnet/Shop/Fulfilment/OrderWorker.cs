using Haya;

namespace Shop.Fulfilment;

[App(
    Name = "OrderWorker",
    Description = "Picks up placed orders and books their shipment",
    System = "Shop",
    Owner = "Fulfilment Team",
    Repository = "org/shop",
    Technology = ".NET 10 / Worker Service",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "2",
    Tags = ["batch", "shipping"])]
public class OrderWorker;

[Responsibility(App = "OrderWorker", Description = "Books a shipment for every placed order")]
[Collaborator(Name = "Parcel Carrier",
    App = "OrderWorker",
    Relationship = Relationship.External,
    Direction = Direction.Downstream,
    System = "Carrier",
    Description = "Delivers parcels",
    Protocol = "HTTPS",
    DataDescription = "Book shipment",
    Owner = "Carrier")]
public class ShipmentBooker(ShipmentLabels labels)
{
    public Task<bool> Book(string orderId) => labels.Print(orderId);
}

// Not annotated: it is walked through when tracing dependencies between annotated classes (ADR018).
public class ShipmentLabels
{
    public Task<bool> Print(string orderId) => Task.FromResult(orderId.Length > 0);
}
