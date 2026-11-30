namespace Shop.Catalog.PricingService;

public class PricingException(string message, Exception? inner = null) : Exception(message, inner);

public class UnsupportedCurrencyException(string currency) : PricingException($"No rate for {currency}");

public class RulesUnavailableException(Exception? inner) : PricingException("The pricing rules cannot be loaded", inner);

public class BasketTooLargeException(int count, int max) : PricingException($"{count} skus asked, {max} allowed");

public record RpcStatus(int Code, string Message)
{
    public static RpcStatus From(Exception error) => error switch
    {
        BasketTooLargeException e => new RpcStatus(3, e.Message),
        UnsupportedCurrencyException e => new RpcStatus(3, e.Message),
        RulesUnavailableException e => new RpcStatus(14, e.Message),
        _ => new RpcStatus(13, "Internal error")
    };
}
