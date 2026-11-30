namespace Shop.Warehouse.StockLevels;

public static class StockLevelsErrorCodes
{
    public const string TooManySkus = "stock.too_many_skus";
    public const string SourceUnavailable = "stock.source_unavailable";
    public const string UnknownSku = "stock.unknown_sku";
    public const string BadRequest = "stock.bad_request";
}

public abstract class StockLevelsException(string code, string message, Exception? inner = null) : Exception(message, inner)
{
    public string Code { get; } = code;
}

public class StockSourceUnavailableException(string message, Exception? inner = null)
    : StockLevelsException(StockLevelsErrorCodes.SourceUnavailable, message, inner);

public class UnknownSkuException(string sku)
    : StockLevelsException(StockLevelsErrorCodes.UnknownSku, $"No stock record for {sku}")
{
    public string Sku { get; } = sku;
}

public record ProblemDetails(string Code, string Title, int Status)
{
    public static ProblemDetails From(StockLevelsException ex) => ex switch
    {
        UnknownSkuException => new ProblemDetails(ex.Code, ex.Message, 404),
        StockSourceUnavailableException => new ProblemDetails(ex.Code, "Stock is temporarily unavailable", 503),
        _ => new ProblemDetails(ex.Code, ex.Message, 400)
    };
}
