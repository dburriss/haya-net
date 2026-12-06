import { App, AppKind, Collaborator, Direction, Relationship, Responsibility } from "@haya/annotations";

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
})
export class ReceiptSender {
  send(orderId: string): Promise<void> {
    return Promise.resolve();
  }
}
