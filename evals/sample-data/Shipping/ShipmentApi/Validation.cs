namespace Shop.Shipping.ShipmentApi;

public static class ShipmentValidator
{
    public const int MaxWeightGrams = 70_000;

    public static string? Validate(CreateShipmentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.OrderId)) return "An order id is required";
        if (request.WeightGrams <= 0 || request.WeightGrams > MaxWeightGrams)
            return $"Weight must be between 1 and {MaxWeightGrams} grams";
        if (request.Destination.CountryCode.Length != 2) return "Country must be a two letter code";
        if (string.IsNullOrWhiteSpace(request.Destination.PostalCode)) return "A postal code is required";
        return null;
    }
}
