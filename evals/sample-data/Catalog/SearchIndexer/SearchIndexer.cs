using Confluent.Kafka;
using Elastic.Clients.Elasticsearch;
using Haya;

[assembly: App(
    Name = "SearchIndexer",
    Description = "Keeps the search index up to date",
    System = "Catalog",
    Repository = "shop/searchindexer",
    Owner = "Catalog team",
    Technology = ".NET 10",
    Kind = AppKind.Worker,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "search", "batch" })]

namespace Shop.Catalog.SearchIndexer;

[Responsibility(Description = "Updates the index when products change")]
public class SearchIndexer(CatalogEventsClient catalogEvents)
{
    private readonly IndexWriter _writer = new(new ElasticsearchClient());

    public async Task Handle(ProductChanged change)
    {
        if (ChangeReader.IsRemoval(change))
        {
            await _writer.Remove(change.Sku);
            return;
        }

        await _writer.Put(IndexDocument.From(change));
    }

    public async Task<int> RunOnce()
    {
        var polled = await catalogEvents.ConsumeChanges(new CatalogEventsRequest());
        if (polled is null) return 0;

        await Handle(ChangeReader.Read(polled.Message.Key, polled.Message.Value));
        catalogEvents.Commit(polled);
        return 1;
    }
}

[Collaborator(
    Interaction = Interaction.Consumes,
    Technology = "Kafka",
    Protocol = "Kafka",
    DataDescription = "Consume changes",
    Description = "Stream of product changes",
    Name = "CatalogEvents",
    System = "Catalog",
    Relationship = Relationship.Internal,
    Repository = "shop/catalogevents",
    Owner = "Catalog team")]
public class CatalogEventsClient(IConsumer<string, string> consumer)
{
    private bool _subscribed;

    public Task<ConsumeResult<string, string>?> ConsumeChanges(CatalogEventsRequest request)
    {
        if (!_subscribed)
        {
            consumer.Subscribe(request.Topic);
            _subscribed = true;
        }
        return Task.FromResult(consumer.Consume(request.Wait));
    }

    public void Commit(ConsumeResult<string, string> result) => consumer.Commit(result);
}
