namespace Shop.Ordering.Common;

/// <summary>Where an order is in its life, from the moment checkout accepts it until it is delivered or cancelled.</summary>
public enum OrderStatus
{
    Placed,
    Paid,
    Dispatched,
    Delivered,
    Cancelled
}
