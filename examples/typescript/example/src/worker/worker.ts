import { App, AppKind, Collaborator, Direction, Interaction, Relationship, Responsibility } from "@haya/annotations";

// The second application of the example: this folder is its own package (it has a package.json), so everything in it
// belongs to ReceiptWorker.
@App({
  name: "ReceiptWorker",
  description: "Sends a receipt once an order is paid",
  system: "Ordering",
  owner: "Ordering Team",
  repository: "org/receipt-worker",
  technology: ".NET 10 / Worker Service",
  kind: AppKind.Worker,
  lifecycle: "production",
  tier: "2",
})
export class ReceiptWorkerApp {}

@Responsibility({ description: "Sends a receipt for each paid order" })
@Collaborator({
  name: "Email Provider",
  relationship: Relationship.External,
  direction: Direction.Downstream,
  system: "Email",
  description: "Delivers email to customers",
  protocol: "SMTP",
  dataDescription: "Send receipt",
  owner: "Email Vendor",
  responsibilities: ["Sends a receipt for each paid order"],
})
export class ReceiptSender {
  send(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}

// Consumes what PaymentsApi publishes to the same broker. `Consumes` implies `Upstream`.
@Responsibility({ description: "Turns each completed payment into a receipt to send" })
@Collaborator({
  name: "Payment Events",
  system: "Ordering",
  relationship: Relationship.Internal,
  interaction: Interaction.Consumes,
  technology: "MQTT broker",
  protocol: "MQTT",
  dataDescription: "PaymentCompleted",
  responsibilities: ["Turns each completed payment into a receipt to send"],
})
export class PaymentCompletedListener {
  constructor(private readonly sender: ReceiptSender) {}

  handle(orderId: string): Promise<void> {
    return this.sender.send(orderId);
  }
}

// Consumes the same Payment Events for a different capability. `responsibilities` on the collaborator narrows what reaches
// this class: a flow into ReceiptWorker through Payment Events continues into the receipt entry only, not into this one.
@Responsibility({ description: "Keeps an audit trail of payments" })
@Collaborator({
  name: "Payment Events",
  system: "Ordering",
  relationship: Relationship.Internal,
  interaction: Interaction.Consumes,
  technology: "MQTT broker",
  protocol: "MQTT",
  dataDescription: "PaymentCompleted",
  responsibilities: ["Keeps an audit trail of payments"],
})
export class PaymentAuditListener {
  audit(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}
