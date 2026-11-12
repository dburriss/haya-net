namespace Shop.Catalog.ImageStore;

public static class ObjectTags
{
    public const string Source = "source";
    public const string Generated = "generated";

    public static IReadOnlyDictionary<string, string> ForVariant(int width) =>
        new Dictionary<string, string> { [Source] = "image-service", [Generated] = "true", ["width"] = width.ToString() };

    public static IReadOnlyDictionary<string, string> ForOriginal(string uploadedBy) =>
        new Dictionary<string, string> { [Source] = uploadedBy, [Generated] = "false" };
}
