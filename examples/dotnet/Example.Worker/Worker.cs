using Haya;

namespace Example.Worker;

// The second application of the solution: the project declares its own app, so everything in it belongs to ReceiptWorker.
[App(
    Name = "ReceiptWorker",
    Description = "Sends a receipt once an order is paid",
    System = "Ordering",
    Owner = "Ordering Team",
    Repository = "org/receipt-worker",
    Technology = ".NET 10 / Worker Service",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "2")]
public class ReceiptWorkerApp;

[Responsibility(Description = "Sends a receipt for each paid order")]
[Collaborator(Name = "Email Provider",
    Relationship = Relationship.External,
    Direction = Direction.Downstream,
    System = "Email",
    Description = "Delivers email to customers",
    Protocol = "SMTP",
    DataDescription = "Send receipt",
    Owner = "Email Vendor")]
public class ReceiptSender
{
    public Task Send(string orderId) => Task.CompletedTask;
}
