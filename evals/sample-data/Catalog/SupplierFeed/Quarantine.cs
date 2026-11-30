namespace Shop.Catalog.SupplierFeed;

/// <summary>Refused files are not thrown away: somebody usually wants to see what the supplier actually sent.</summary>
public class QuarantineShelf(InboxOptions inbox, QuarantineOptions options)
{
    public async Task Put(string fingerprint, byte[] file)
    {
        Directory.CreateDirectory(inbox.QuarantineDirectory);
        await File.WriteAllBytesAsync(Path.Combine(inbox.QuarantineDirectory, $"{fingerprint}.csv"), file);
    }

    public int Clear(DateTimeOffset now)
    {
        if (!Directory.Exists(inbox.QuarantineDirectory)) return 0;

        var removed = 0;
        foreach (var path in Directory.GetFiles(inbox.QuarantineDirectory, "*.csv"))
        {
            if (now - File.GetCreationTimeUtc(path) <= TimeSpan.FromDays(options.KeepDays)) continue;
            File.Delete(path);
            removed++;
        }
        return removed;
    }
}
