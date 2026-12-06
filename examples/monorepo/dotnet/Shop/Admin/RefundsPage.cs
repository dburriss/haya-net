using Haya;

namespace Shop.Admin;

[Responsibility(App = "AdminPortal", Description = "Refunds an order on request of a customer")]
[Collaborator(Name = "StorefrontApi",
    App = "AdminPortal",
    System = "Shop",
    Relationship = Relationship.Internal,
    Direction = Direction.Downstream,
    Protocol = "HTTPS",
    DataDescription = "Refund order")]
public class RefundsPage
{
    public Task<bool> Refund(string orderId, int amountInCents) => Task.FromResult(amountInCents > 0);
}
