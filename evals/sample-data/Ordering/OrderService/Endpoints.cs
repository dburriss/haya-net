namespace Shop.Ordering.OrderService;

public record PlaceOrderBody(string BasketId, string CustomerId, string Currency, List<PlaceOrderLine> Lines, string? PaymentReference);

public record PlaceOrderLine(string Sku, int Quantity, decimal UnitPrice, string TaxClass);

public record OrderResponse(string Id, string Status, decimal Total, string Currency, int LineCount);

public record Reply(int Status, object? Body);

/// <summary>The HTTP face of the order service: translate requests, call the entry class, translate failures.</summary>
public static class OrderEndpoints
{
    public static async Task<Reply> Place(OrderService orders, PlaceOrderBody body)
    {
        var basket = new Basket(body.BasketId, body.CustomerId, body.Currency,
            body.Lines.Select(l => new BasketLine(l.Sku, l.Quantity, l.UnitPrice, l.TaxClass)).ToList(), body.PaymentReference);
        try
        {
            var order = await orders.PlaceOrder(basket);
            return new Reply(201, OrderResponseMapper.ToResponse(order));
        }
        catch (ArgumentException e)
        {
            return new Reply(400, new { error = e.Message });
        }
        catch (InvalidOperationException e)
        {
            return new Reply(409, new { error = e.Message });
        }
    }

    public static async Task<Reply> Cancel(OrderService orders, string orderId)
    {
        try
        {
            await orders.CancelOrder(orderId);
            return new Reply(204, null);
        }
        catch (KeyNotFoundException)
        {
            return new Reply(404, null);
        }
        catch (InvalidOperationException e)
        {
            return new Reply(409, new { error = e.Message });
        }
    }
}

public static class OrderResponseMapper
{
    public static OrderResponse ToResponse(Order order) =>
        new(order.Id, order.Status.ToString(), order.Total, order.Currency, order.Lines.Count);
}
