using Haya;

namespace Shop.Storefront;

// One project, three apps. Each app is declared with `[App]` on a class (ADR027). A project that declares several apps cannot
// guess which one a class belongs to, so a class names its app with `App = "..."`, or is placed by what reaches it (PricingRules).
//
// This is the customer-facing API. A `User` on the class that carries `[App]` attaches to the app as a whole.
// What the system is, once; its repository is the repository of every app that names none (ADR041).
[System("Shop",
    Description = "The web shop: browsing, checkout, fulfilment and support",
    Owner = "Shop Team",
    Repository = "org/shop")]
[App(
    Name = "StorefrontApi",
    Description = "Serves the web shop and the shopper app",
    System = "Shop",
    Owner = "Storefront Team",
    Technology = ".NET 10 / ASP.NET Core",
    Kind = AppKind.Api,
    Lifecycle = "production",
    Tier = "1",
    Tags = ["customer-facing", "checkout"])]
[User("Customer",
    App = "StorefrontApi",
    Relationship = Relationship.External,
    Description = "Buys from the web shop",
    DataDescription = "Browses and buys")]
public class StorefrontApi;
