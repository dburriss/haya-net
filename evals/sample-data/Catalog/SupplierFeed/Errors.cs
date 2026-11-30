namespace Shop.Catalog.SupplierFeed;

public class FeedException(string message) : Exception(message);

public class FeedRefusedException(string reason) : FeedException(reason);

public class InboxUnavailableException(string directory, Exception inner) : Exception($"The inbox {directory} cannot be written", inner);
