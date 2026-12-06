using Haya;

namespace Shop.Storefront;

[Responsibility(App = "StorefrontApi", Description = "Keeps a customer's basket")]
// A mobile app is a user too: a client of the app with no system of its own.
[User("Shopper App",
    App = "StorefrontApi",
    Kind = AppKind.MobileApp,
    Relationship = Relationship.External,
    Description = "iOS and Android app of the shop",
    Technology = "Swift / Kotlin",
    DataDescription = "Edits the basket")]
public class BasketController(CheckoutService checkout)
{
    public Task<bool> Pay(string basketId, string cardToken, int amountInCents) => checkout.Place(basketId, cardToken, amountInCents);
}
