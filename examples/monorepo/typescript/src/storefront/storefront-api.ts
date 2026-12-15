import { App, AppKind, System, Relationship, User } from "@haya/annotations";

// One package, three apps. Each app is declared with `@App` on a class (ADR027). A package that declares several apps cannot
// guess which one a class belongs to, so a class names its app with `app: "..."`, or is placed by what reaches it (PricingRules).
//
// This is the customer-facing API. A `@User` on the class that carries `@App` attaches to the app as a whole.
// What the system is, once; its repository is the repository of every app that names none (ADR041).
@System({
  name: "Shop",
  description: "The web shop: browsing, checkout, fulfilment and support",
  owner: "Shop Team",
  repository: "org/shop",
})
@App({
  name: "StorefrontApi",
  description: "Serves the web shop and the shopper app",
  system: "Shop",
  owner: "Storefront Team",
  technology: ".NET 10 / ASP.NET Core",
  kind: AppKind.Api,
  lifecycle: "production",
  tier: "1",
  tags: ["customer-facing", "checkout"],
})
@User("Customer", {
  app: "StorefrontApi",
  relationship: Relationship.External,
  description: "Buys from the web shop",
  dataDescription: "Browses and buys",
})
export class StorefrontApi {}
