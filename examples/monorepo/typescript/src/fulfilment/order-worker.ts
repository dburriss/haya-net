import { App, AppKind, Collaborator, Direction, Relationship, Responsibility } from "@haya/annotations";

@App({
  name: "OrderWorker",
  description: "Picks up placed orders and books their shipment",
  system: "Shop",
  owner: "Fulfilment Team",
  repository: "org/shop",
  technology: ".NET 10 / Worker Service",
  kind: AppKind.Worker,
  lifecycle: "production",
  tier: "2",
  tags: ["batch", "shipping"],
})
export class OrderWorker {}

@Responsibility({ app: "OrderWorker", description: "Books a shipment for every placed order" })
@Collaborator({
  name: "Parcel Carrier",
  app: "OrderWorker",
  relationship: Relationship.External,
  direction: Direction.Downstream,
  system: "Carrier",
  description: "Delivers parcels",
  protocol: "HTTPS",
  dataDescription: "Book shipment",
  owner: "Carrier",
})
export class ShipmentBooker {
  constructor(private readonly labels: ShipmentLabels) {}

  book(orderId: string): Promise<boolean> {
    return this.labels.print(orderId);
  }
}

// Not annotated: it is walked through when tracing dependencies between annotated classes (ADR018).
export class ShipmentLabels {
  print(orderId: string): Promise<boolean> {
    return Promise.resolve(orderId.length > 0);
  }
}
