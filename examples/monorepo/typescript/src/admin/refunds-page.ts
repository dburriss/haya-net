import { Collaborator, Direction, Relationship, Responsibility } from "@haya/annotations";

@Responsibility({ app: "AdminPortal", description: "Refunds an order on request of a customer" })
@Collaborator({
  name: "StorefrontApi",
  app: "AdminPortal",
  system: "Shop",
  relationship: Relationship.Internal,
  direction: Direction.Downstream,
  protocol: "HTTPS",
  dataDescription: "Refund order",
})
export class RefundsPage {
  refund(orderId: string, amountInCents: number): Promise<boolean> {
    return Promise.resolve(amountInCents > 0);
  }
}
