namespace Shop.Shipping.ShipmentApi;

public class IllegalTransitionException(ShipmentStatus from, ShipmentStatus to)
    : InvalidOperationException($"A shipment cannot go from {from} to {to}")
{
    public ShipmentStatus From { get; } = from;
    public ShipmentStatus To { get; } = to;
}

public class ShipmentNotFoundException(string orderId) : Exception($"No shipment for order {orderId}")
{
    public string OrderId { get; } = orderId;
}

public class CustomsDeclarationMissingException(string countryCode)
    : Exception($"A customs declaration is required for parcels to {countryCode}");

public record ApiProblem(string Type, string Title, int Status)
{
    public static ApiProblem From(Exception ex) => ex switch
    {
        ShipmentNotFoundException => new ApiProblem("shipment/not-found", ex.Message, 404),
        IllegalTransitionException => new ApiProblem("shipment/illegal-transition", ex.Message, 409),
        CustomsDeclarationMissingException => new ApiProblem("shipment/customs", ex.Message, 422),
        _ => new ApiProblem("shipment/unexpected", "Unexpected error", 500)
    };
}
