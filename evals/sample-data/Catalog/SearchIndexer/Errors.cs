namespace Shop.Catalog.SearchIndexer;

public class IndexingException(string message, Exception? inner = null) : Exception(message, inner);

public class UnreadableChangeException(string key, Exception inner) : IndexingException($"Message {key} cannot be read", inner);

public class IndexRejectedException(string sku, string reason) : IndexingException($"{sku}: {reason}");

public static class ErrorKinds
{
    public static bool IsTransient(Exception error) => error is IOException or TimeoutException or HttpRequestException;
}
