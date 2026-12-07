using Haya;

namespace Shop.Storefront;

[Responsibility(App = "StorefrontApi", Description = "Turns a basket into a paid order")]
[Collaborator(Name = "Payment Provider",
    App = "StorefrontApi",
    Relationship = Relationship.External,
    Direction = Direction.Downstream,
    System = "Payments",
    Description = "Charges cards",
    Protocol = "HTTPS",
    DataDescription = "Charge card",
    Owner = "Payment Vendor")]
// Another app of the same project and system, reached over a queue.
[Collaborator(Name = "OrderWorker",
    App = "StorefrontApi",
    System = "Shop",
    Relationship = Relationship.Internal,
    Direction = Direction.Downstream,
    Protocol = "AMQP",
    DataDescription = "Order placed")]
public class CheckoutService(PriceList prices)
{
    public Task<bool> Place(string basketId, string cardToken, int amountInCents) => Task.FromResult(prices.Total(amountInCents) > 0);
}
