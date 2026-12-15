using Haya;

namespace Example;

// A collaborator is drawn in a capability's flow only when it names the responsibilities it uses or serves (ADR045): the
// callers and the Visa, Shipping and event links below name "Handles order processing" or the receipt capability, and the
// Support Agent and Shopper App name the capability they serve ("Refunds an order", "Checks out a cart"), not order processing.
// The application's entry point: `App` goes on a class (ADR027). It carries no responsibility or collaborator, so it is not
// drawn as a component. A `User` on it attaches to the application as a whole.
[User("Customer",
    Relationship = Relationship.External,
    Description = "Pays for the items in their cart",
    DataDescription = "Uses the payments API")]
[System("Ordering",
    Description = "Takes customer orders and gets them paid",
    Owner = "Ordering Team")]
[App(
    Name = "PaymentsApi",
    Description = "Handles processing payment for a shopping cart",
    System = "Ordering",
    Owner = "Ordering Team",
    Repository = "org/payment-api",
    Technology = ".NET 10 / ASP.NET Core",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = ["payments", "PCI"])]
public class PaymentsApi;

[Responsibility(Description = "Handles order processing", Tags = ["pci", "card-payments"])]
public class CreditCardPaymentUsecase(CardGateway gateway, ShippingService shipping, PaymentEventPublisher events)
{
    public async Task<bool> Pay(string orderId, string cardToken, int amountInCents)
    {
        var paid = await gateway.Charge(cardToken, amountInCents);
        if (paid) await shipping.Ship(orderId);
        if (paid) await events.Publish(orderId);
        return paid;
    }
}

// Not annotated: walked through when tracing dependencies between annotated classes (ADR018).
public class PaymentService(CardGateway gateway)
{
    public Task<bool> Authorise(string cardToken, int amountInCents) => gateway.Charge(cardToken, amountInCents);
}

public class CardGateway(VisaPaymentService visa)
{
    public Task<bool> Charge(string cardToken, int amountInCents) => visa.Charge(cardToken, amountInCents);

    public Task<bool> RetryWith(PaymentService service, string cardToken, int amountInCents) => service.Authorise(cardToken, amountInCents);
}

public interface IPaymentFlow
{
    Task<bool> Start(string orderId, string cardToken, int amountInCents);
}

public class CardPaymentFlow(CreditCardPaymentUsecase usecase) : IPaymentFlow
{
    public Task<bool> Start(string orderId, string cardToken, int amountInCents) => usecase.Pay(orderId, cardToken, amountInCents);
}

[Collaborator(Name = "Checkout",
    Relationship = Relationship.Internal,
    Direction = Direction.Upstream,
    System = "WebShop",
    Description = "Handles cart checkout for a customer",
    Technology = "TypeScript",
    Protocol = "HTTPS",
    DataDescription = "Request payment",
    Repository = "org/checkout-api",
    Owner = "Checkout Team",
    Responsibilities = ["Handles order processing"])]
// An AI agent that calls the API on behalf of the support team.
[User("Support Agent",
    Kind = AppKind.Agent,
    Relationship = Relationship.Internal,
    Description = "LLM agent that helps the support team",
    Protocol = "MCP",
    DataDescription = "Refunds an order",
    Responsibilities = ["Refunds an order"])]
[Responsibility(Description = "Refunds an order")]
public class PaymentsController(CreditCardPaymentUsecase usecase, PaymentService payments)
{
    public Task<bool> Post(string orderId, string cardToken, int amountInCents) => usecase.Pay(orderId, cardToken, amountInCents);

    public Task<bool> Authorise(string cardToken, int amountInCents) => payments.Authorise(cardToken, amountInCents);
}

[Collaborator(Name = "Visa Payment Provider",
    Protocol = "HTTPS",
    Relationship = Relationship.External,
    Direction = Direction.Downstream,
    System = "VISA",
    Description = "Handles payment processing of Visa cards",
    DataDescription = "Process payment",
    Repository = "org/webshop",
    Owner = "Visa",
    Responsibilities = ["Handles order processing"])]
public class VisaPaymentService
{
    public string Endpoint { get; } = "https://visa.example/pay";

    public Task<bool> Charge(string cardToken, int amountInCents) => Task.FromResult(amountInCents > 0);
}

[Collaborator(Name = "Shipping Service",
    Relationship = Relationship.Internal,
    Direction = Direction.Downstream,
    System = "Shipping",
    Description = "Handles shipping of orders",
    Technology = "dotnet",
    Protocol = "MQTT",
    DataDescription = "Ship order",
    Repository = "org/shipping-service",
    Owner = "Shipping Team",
    Responsibilities = ["Handles order processing"])]
public class ShippingService
{
    public Task Ship(string orderId) => Task.CompletedTask;
}

// The same user, on the class where the interaction happens: its description comes from the declaration on `PaymentsApi`.
[User("Customer",
    Relationship = Relationship.External,
    DataDescription = "Pays for an order",
    Responsibilities = ["Handles order processing"])]
// A mobile app is a user too: a client of the application with no system of its own.
[User("Shopper App",
    Kind = AppKind.MobileApp,
    Relationship = Relationship.External,
    Description = "iOS and Android app of the shop",
    Technology = "Swift / Kotlin",
    DataDescription = "Checks out a cart",
    Responsibilities = ["Checks out a cart"])]
[Responsibility(Description = "Checks out a cart")]
public class CustomerPayment(IPaymentFlow flow)
{
    public Task<bool> Pay(string orderId, string cardToken, int amountInCents) => flow.Start(orderId, cardToken, amountInCents);
}

// Another application of the same solution, reached over MQTT. It is declared in the Example.Worker project.
[Collaborator(Name = "ReceiptWorker",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Direction = Direction.Downstream,
    Technology = ".NET 10 / Worker Service",
    Protocol = "MQTT",
    DataDescription = "Payment completed",
    Responsibilities = ["Turns each completed payment into a receipt to send"])]
public class PaymentEvents
{
    public Task Publish(string orderId) => Task.CompletedTask;
}

// `App` names the application this class belongs to. It lives in this project but is part of ReceiptWorker, which is
// declared in another project: without `App` it would belong to PaymentsApi, the app of this project.
[Responsibility(Description = "Records each payment for the receipt", App = "ReceiptWorker")]
public class ReceiptRecorder
{
    public Task Record(string orderId) => Task.CompletedTask;
}

// Events: published to a broker that is only named here, with no `[App]` of its own. ReceiptWorker consumes from it, so it is
// affected when PaymentsApi is down (`haya app impact PaymentsApi --through-events`). `Publishes` implies `Downstream`.
[Collaborator(Name = "Payment Events",
    System = "Ordering",
    Relationship = Relationship.Internal,
    Interaction = Interaction.Publishes,
    Technology = "MQTT broker",
    Protocol = "MQTT",
    DataDescription = "PaymentCompleted",
    Responsibilities = ["Turns each completed payment into a receipt to send"])]
public class PaymentEventPublisher
{
    public Task Publish(string orderId) => Task.CompletedTask;
}

// Noteworthy rather than a responsibility of its own: `Responsibilities` says which capability it matters for.
[Important(Description = "The ledger every order's payment is written to", Responsibilities = ["Handles order processing"])]
public class PaymentLedger
{
    public Task Write(string orderId) => Task.CompletedTask;
}
