namespace Shop.Catalog.CatalogApi;

public abstract class CatalogApiException(string message, int status) : Exception(message)
{
    public int Status { get; } = status;
}

public class ProductNotFoundException(string id) : CatalogApiException($"No product {id}", 404)
{
    public string ProductId { get; } = id;
}

public class UnknownCategoryException(string category) : CatalogApiException($"No category {category}", 404);

public class BadListingRequestException(string reason) : CatalogApiException(reason, 400);

public record Problem(string Title, int Status, string? Detail);

public static class ProblemFactory
{
    public static Problem From(Exception error) => error switch
    {
        CatalogApiException known => new Problem(known.GetType().Name.Replace("Exception", ""), known.Status, known.Message),
        TimeoutException => new Problem("Dependency timeout", 504, null),
        _ => new Problem("Unexpected error", 500, null)
    };
}
