import { Collaborator, Direction, Relationship, Responsibility } from "@haya/annotations";
import { PriceList } from "./pricing-rules.ts";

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
  constructor(private readonly prices: PriceList) {}

  place(basketId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return Promise.resolve(this.prices.total(amountInCents) > 0);
  }
}
