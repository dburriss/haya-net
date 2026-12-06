import { AppKind, Relationship, Responsibility, User } from "@haya/annotations";
import { CheckoutService } from "./checkout-service.ts";

@Responsibility({ app: "StorefrontApi", description: "Keeps a customer's basket" })
// A mobile app is a user too: a client of the app with no system of its own.
@User("Shopper App", {
  app: "StorefrontApi",
  kind: AppKind.MobileApp,
  relationship: Relationship.External,
  description: "iOS and Android app of the shop",
  technology: "Swift / Kotlin",
  dataDescription: "Edits the basket",
})
export class BasketController {
  constructor(private readonly checkout: CheckoutService) {}

  pay(basketId: string, cardToken: string, amountInCents: number): Promise<boolean> {
    return this.checkout.place(basketId, cardToken, amountInCents);
  }
}
