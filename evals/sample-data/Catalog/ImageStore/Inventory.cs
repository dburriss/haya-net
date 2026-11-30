namespace Shop.Catalog.ImageStore;

public record StoredObject(string Key, long Bytes, DateTimeOffset LastModified);

public record BucketUsage(long OriginalBytes, long VariantBytes, int Originals, int Variants);

/// <summary>Adds up what a bucket listing contains. The cost report uses it to show how much the variants weigh.</summary>
public static class UsageReport
{
    public static BucketUsage Summarise(IEnumerable<StoredObject> objects)
    {
        long originalBytes = 0, variantBytes = 0;
        int originals = 0, variants = 0;
        foreach (var o in objects)
        {
            if (KeyParser.IsVariant(o.Key))
            {
                variants++;
                variantBytes += o.Bytes;
            }
            else
            {
                originals++;
                originalBytes += o.Bytes;
            }
        }
        return new BucketUsage(originalBytes, variantBytes, originals, variants);
    }

    public static double VariantShare(BucketUsage usage) =>
        usage.OriginalBytes + usage.VariantBytes == 0 ? 0 : usage.VariantBytes / (double)(usage.OriginalBytes + usage.VariantBytes);
}
