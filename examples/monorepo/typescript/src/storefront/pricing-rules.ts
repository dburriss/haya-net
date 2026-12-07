import { Responsibility } from "@haya/annotations";
import { DiscountCodes } from "./discount-codes.ts";

// No `app` here: the package declares three apps, so a class cannot be placed by its package. It is placed by what reaches
// it: CheckoutService (StorefrontApi) uses PriceList, which uses PricingRules, so PricingRules belongs to StorefrontApi.
@Responsibility({ description: "Prices a basket: discounts and delivery costs", tags: ["pricing", "rules-engine"] })
export class PricingRules {
  total(amountInCents: number): number {
    return amountInCents;
  }
}

// Not annotated: the walk goes through it from CheckoutService to PricingRules.
export class PriceList {
  constructor(
    private readonly rules: PricingRules,
    private readonly codes: DiscountCodes,
  ) {}

  total(amountInCents: number): number {
    return this.rules.total(amountInCents) - this.codes.discount("", amountInCents);
  }
}
