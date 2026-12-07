import { Important } from "@haya/annotations";

// Only @Important: no responsibility and no `app`. It is a component because of the decorator, and placed by what reaches it:
// PriceList (reached from CheckoutService, StorefrontApi) takes it, so it belongs to StorefrontApi.
@Important({ description: "A code that is applied twice is refunded twice: keep its rules in one place", tags: ["pricing", "discounts"] })
export class DiscountCodes {
  discount(code: string, amountInCents: number): number {
    return code.length === 0 ? 0 : Math.floor(amountInCents / 10);
  }
}
