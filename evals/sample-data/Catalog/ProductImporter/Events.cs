namespace Shop.Catalog.ProductImporter;

public interface IImportEvent
{
    string FeedId { get; }
    DateTimeOffset At { get; }
}

public record ImportStarted(string FeedId, DateTimeOffset At) : IImportEvent;

public record ImportFinished(string FeedId, ImportReport Report, DateTimeOffset At) : IImportEvent;

public record ImportAborted(string FeedId, int Rejected, DateTimeOffset At) : IImportEvent;
