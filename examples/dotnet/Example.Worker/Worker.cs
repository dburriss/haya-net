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
    Owner = "Email Vendor",
    Responsibilities = ["Sends a receipt for each paid order"])]
public class ReceiptSender
{
    public Task Send(string orderId) => Task.CompletedTask;
}

// Consumes what PaymentsApi publishes to the same broker. `Consumes` implies `Upstream`.
[Responsibility(Description = "Turns each completed payment into a receipt to send")]
[Collaborator(Name = "Payment Events",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Interaction = Interaction.Consumes,
    Technology = "MQTT broker",
    Protocol = "MQTT",
    DataDescription = "PaymentCompleted",
    Responsibilities = ["Turns each completed payment into a receipt to send"])]
public class PaymentCompletedListener(ReceiptSender sender)
{
    public Task Handle(string orderId) => sender.Send(orderId);
}

// Consumes the same Payment Events for a different capability. `Responsibilities` on the collaborator narrows what reaches
// this class: a flow into ReceiptWorker through Payment Events continues into the receipt entry only, not into this one.
[Responsibility(Description = "Keeps an audit trail of payments")]
[Collaborator(Name = "Payment Events",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Interaction = Interaction.Consumes,
    Technology = "MQTT broker",
    Protocol = "MQTT",
    DataDescription = "PaymentCompleted",
    Responsibilities = ["Keeps an audit trail of payments"])]
public class PaymentAuditListener
{
    public Task Audit(string orderId) => Task.CompletedTask;
}
