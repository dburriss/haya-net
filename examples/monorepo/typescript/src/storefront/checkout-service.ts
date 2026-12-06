import { Collaborator, Direction, Relationship, Responsibility } from "@haya/annotations";

@Responsibility({ app: "StorefrontApi", description: "Turns a basket into a paid order" })
@Collaborator({
  name: "Payment Provider",
  app: "StorefrontApi",
  relationship: Relationship.External,
  direction: Direction.Downstream,
  system: "Payments",
  description: "Charges cards",
  protocol: "HTTPS",
  dataDescription: "Charge card",
  owner: "Payment Vendor",
})
// Another app of the same package and system, reached over a queue.
@Collaborator({
  name: "OrderWorker",
  app: "StorefrontApi",
  system: "Shop",
  relationship: Relationship.Internal,
  direction: Direction.Downstream,
  protocol: "AMQP",
  dataDescription: "Order placed",
})
export class CheckoutService {
  place(basketId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return Promise.resolve(amountInCents > 0);
  }
}
