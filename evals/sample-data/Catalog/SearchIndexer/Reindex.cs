using Microsoft.Extensions.Logging;

namespace Shop.Catalog.SearchIndexer;

public record ReindexProgress(string Target, int Written, int Failed);

/// <summary>Writes every product of a snapshot into the next index version and reports progress. Switching the alias is a manual step.</summary>
public class ReindexJob(IndexWriter writer, ReindexOptions options, ILogger<ReindexJob> log)
{
    public async Task<ReindexProgress> Run(IEnumerable<ProductChanged> snapshot, CancellationToken ct)
    {
        var target = IndexSettings.NextIndexName(options);
        var written = 0;
        var failed = 0;

        foreach (var chunk in snapshot.Chunk(options.Parallelism * 50))
        {
            ct.ThrowIfCancellationRequested();
            foreach (var change in chunk)
            {
                try
                {
                    await writer.Put(IndexDocument.From(change));
                    written++;
                }
                catch (IOException ex)
                {
                    failed++;
                    log.LogError(ex, "Reindex of {Sku} into {Target} failed", change.Sku, target);
                }
            }
        }
        return new ReindexProgress(target, written, failed);
    }
}
