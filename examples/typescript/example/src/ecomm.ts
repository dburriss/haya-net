import { App, AppKind, System, Collaborator, Direction, Important, Interaction, Relationship, Responsibility, User } from "@haya/annotations";

// A collaborator is drawn in a capability's flow only when it names the responsibilities it uses or serves (ADR045): the
// callers and the Visa, Shipping and event links below name "Handles order processing" or the receipt capability, and the
// Support Agent and Shopper App name the capability they serve ("Refunds an order", "Checks out a cart"), not order processing.
// The application's entry point: `@App` goes on a class (ADR027). It carries no responsibility or collaborator, so it is not
// drawn as a component. A `@User` on it attaches to the application as a whole.
@User("Customer", {
  relationship: Relationship.External,
  description: "Pays for the items in their cart",
  dataDescription: "Uses the payments API",
})
@System({
  name: "Ordering",
  description: "Takes customer orders and gets them paid",
  owner: "Ordering Team",
})
@App({
  name: "PaymentsApi",
  description: "Handles processing payment for a shopping cart",
  system: "Ordering",
  owner: "Ordering Team",
  repository: "org/payment-api",
  technology: ".NET 10 / ASP.NET Core",
  kind: AppKind.Api,
  lifecycle: "production",
  tier: "1",
  tags: ["payments", "PCI"],
})
export class PaymentsApi {}

@Responsibility({ description: "Handles order processing", tags: ["pci", "card-payments"] })
export class CreditCardPaymentUsecase {
  constructor(
    private readonly gateway: CardGateway,
    private readonly shipping: ShippingService,
    private readonly events: PaymentEventPublisher,
  ) {}

  async pay(orderId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    const paid = await this.gateway.charge(cardToken, amountInCents);
    if (paid) await this.shipping.ship(orderId);
    if (paid) await this.events.publish(orderId);
    return paid;
  }
}

// Not annotated: walked through when tracing dependencies between annotated classes (ADR018).
export class PaymentService {
  constructor(private readonly gateway: CardGateway) {}

  authorise(cardToken: string, amountInCents: number): Promise<boolean> {
    return this.gateway.charge(cardToken, amountInCents);
  }
}

export class CardGateway {
  constructor(private readonly visa: VisaPaymentService) {}

  charge(cardToken: string, amountInCents: number): Promise<boolean> {
    return this.visa.charge(cardToken, amountInCents);
  }

  retryWith(service: PaymentService, cardToken: string, amountInCents: number): Promise<boolean> {
    return service.authorise(cardToken, amountInCents);
  }
}

export interface IPaymentFlow {
  start(orderId: string, cardToken: string, amountInCents: number): Promise<boolean>;
}

export class CardPaymentFlow implements IPaymentFlow {
  constructor(private readonly usecase: CreditCardPaymentUsecase) {}

  start(orderId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return this.usecase.pay(orderId, cardToken, amountInCents);
  }
}

@Collaborator({
  name: "Checkout",
  relationship: Relationship.Internal,
  direction: Direction.Upstream,
  system: "WebShop",
  description: "Handles cart checkout for a customer",
  technology: "TypeScript",
  protocol: "HTTPS",
  dataDescription: "Request payment",
  repository: "org/checkout-api",
  owner: "Checkout Team",
  responsibilities: ["Handles order processing"],
})
// An AI agent that calls the API on behalf of the support team.
@User("Support Agent", {
  kind: AppKind.Agent,
  relationship: Relationship.Internal,
  description: "LLM agent that helps the support team",
  protocol: "MCP",
  dataDescription: "Refunds an order",
  responsibilities: ["Refunds an order"],
})
@Responsibility({ description: "Refunds an order" })
export class PaymentsController {
  constructor(
    private readonly usecase: CreditCardPaymentUsecase,
    private readonly payments: PaymentService,
  ) {}

  post(orderId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return this.usecase.pay(orderId, cardToken, amountInCents);
  }

  authorise(cardToken: string, amountInCents: number): Promise<boolean> {
    return this.payments.authorise(cardToken, amountInCents);
  }
}

@Collaborator({
  name: "Visa Payment Provider",
  protocol: "HTTPS",
  relationship: Relationship.External,
  direction: Direction.Downstream,
  system: "VISA",
  description: "Handles payment processing of Visa cards",
  dataDescription: "Process payment",
  repository: "org/webshop",
  owner: "Visa",
  responsibilities: ["Handles order processing"],
})
export class VisaPaymentService {
  readonly endpoint: string = "https://visa.example/pay";

  charge(cardToken: string, amountInCents: number): Promise<boolean> {
    return Promise.resolve(amountInCents > 0);
  }
}

@Collaborator({
  name: "Shipping Service",
  relationship: Relationship.Internal,
  direction: Direction.Downstream,
  system: "Shipping",
  description: "Handles shipping of orders",
  technology: "dotnet",
  protocol: "MQTT",
  dataDescription: "Ship order",
  repository: "org/shipping-service",
  owner: "Shipping Team",
  responsibilities: ["Handles order processing"],
})
export class ShippingService {
  ship(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}

// The same user, on the class where the interaction happens: its description comes from the declaration on `PaymentsApi`.
@User("Customer", {
  relationship: Relationship.External,
  dataDescription: "Pays for an order",
  responsibilities: ["Handles order processing"],
})
// A mobile app is a user too: a client of the application with no system of its own.
@User("Shopper App", {
  kind: AppKind.MobileApp,
  relationship: Relationship.External,
  description: "iOS and Android app of the shop",
  technology: "Swift / Kotlin",
  dataDescription: "Checks out a cart",
  responsibilities: ["Checks out a cart"],
})
@Responsibility({ description: "Checks out a cart" })
export class CustomerPayment {
  constructor(private readonly flow: IPaymentFlow) {}

  pay(orderId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return this.flow.start(orderId, cardToken, amountInCents);
  }
}

// Another application of the same solution, reached over MQTT. It is declared in the worker package (src/worker).
@Collaborator({
  name: "ReceiptWorker",
  system: "Ordering",
  relationship: Relationship.Internal,
  direction: Direction.Downstream,
  technology: ".NET 10 / Worker Service",
  protocol: "MQTT",
  dataDescription: "Payment completed",
  responsibilities: ["Turns each completed payment into a receipt to send"],
})
export class PaymentEvents {
  publish(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}

// `app` names the application this class belongs to. It lives in this package but is part of ReceiptWorker, which is
// declared in another package: without `app` it would belong to PaymentsApi, the app of this package.
@Responsibility({ description: "Records each payment for the receipt", app: "ReceiptWorker" })
export class ReceiptRecorder {
  record(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}

// Events: published to a broker that is only named here, with no `app()` of its own. ReceiptWorker consumes from it, so it is
// affected when PaymentsApi is down (`haya app impact PaymentsApi --through-events`). `Publishes` implies `Downstream`.
@Collaborator({
  name: "Payment Events",
  system: "Ordering",
  relationship: Relationship.Internal,
  interaction: Interaction.Publishes,
  technology: "MQTT broker",
  protocol: "MQTT",
  dataDescription: "PaymentCompleted",
  responsibilities: ["Turns each completed payment into a receipt to send"],
})
export class PaymentEventPublisher {
  publish(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}

// Noteworthy rather than a responsibility of its own: `responsibilities` says which capability it matters for.
@Important({ description: "The ledger every order's payment is written to", responsibilities: ["Handles order processing"] })
export class PaymentLedger {
  write(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}
