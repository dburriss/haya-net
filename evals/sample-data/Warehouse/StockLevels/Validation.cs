namespace Shop.Warehouse.StockLevels;

public static class StockLevelsValidator
{
    public static string? Validate(StockLevelsRequest request)
    {
        if (request.Skus.Count == 0) return "At least one sku is required";
        if (request.Skus.Count > StockLevelPolicy.MaxSkusPerRequest)
            return $"At most {StockLevelPolicy.MaxSkusPerRequest} skus per request";
        if (request.Skus.Any(sku => string.IsNullOrWhiteSpace(sku))) return "Blank skus are not allowed";
        return null;
    }
}
