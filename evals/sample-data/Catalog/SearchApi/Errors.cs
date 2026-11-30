namespace Shop.Catalog.SearchApi;

public class SearchFailedException(string message, Exception? inner = null) : Exception(message, inner);

public class IndexUnavailableException(Exception inner) : SearchFailedException("The search index did not answer", inner);

public record SearchProblem(int Status, string Title)
{
    public static SearchProblem From(Exception error) => error switch
    {
        ArgumentOutOfRangeException => new SearchProblem(400, "Page out of range"),
        IndexUnavailableException => new SearchProblem(503, "Search is temporarily unavailable"),
        _ => new SearchProblem(500, "Search failed")
    };
}
