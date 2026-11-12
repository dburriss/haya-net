namespace Shop.Storefront.WebShop;

public abstract class WebShopException(string message, Exception? inner = null) : Exception(message, inner)
{
    public abstract int HttpStatus { get; }
}

public class ProductNotFoundException(string sku) : WebShopException($"No product with sku {sku}")
{
    public string Sku { get; } = sku;
    public override int HttpStatus => 404;
}

public class UpstreamUnavailableException(string upstream, Exception? inner = null)
    : WebShopException($"{upstream} did not answer in time", inner)
{
    public string Upstream { get; } = upstream;
    public override int HttpStatus => 503;
}

public class InvalidBasketLineException(string reason) : WebShopException(reason)
{
    public override int HttpStatus => 422;
}

public static class ErrorTranslator
{
    public static ProblemDetail ToProblem(Exception error) => error switch
    {
        WebShopException known => new ProblemDetail(known.HttpStatus, known.GetType().Name, known.Message),
        TaskCanceledException => new ProblemDetail(504, "Timeout", "The request took too long"),
        _ => new ProblemDetail(500, "Unexpected", "Something went wrong on our side")
    };
}

public record ProblemDetail(int Status, string Code, string Title);
