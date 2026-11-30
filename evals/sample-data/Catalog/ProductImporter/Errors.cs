namespace Shop.Catalog.ProductImporter;

public class ImportException(string message, Exception? inner = null) : Exception(message, inner);

public class FeedUnreadableException(string feedId, Exception inner) : ImportException($"Feed {feedId} cannot be read", inner);

public class StoreWriteException(int batch, Exception inner) : ImportException($"Batch {batch} could not be written", inner);
