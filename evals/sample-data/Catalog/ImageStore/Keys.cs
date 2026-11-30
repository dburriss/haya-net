namespace Shop.Catalog.ImageStore;

public record ParsedKey(string Prefix, string ImageId, int? Width);

public static class KeyParser
{
    public static ParsedKey? Parse(string key)
    {
        var parts = key.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 && key.StartsWith(Prefixes.Originals, StringComparison.Ordinal))
            return new ParsedKey(Prefixes.Originals, parts[1], null);

        if (parts.Length == 3 && key.StartsWith(Prefixes.Variants, StringComparison.Ordinal)
            && int.TryParse(Path.GetFileNameWithoutExtension(parts[2]), out var width))
            return new ParsedKey(Prefixes.Variants, parts[1], width);

        return null;
    }

    public static bool IsVariant(string key) => key.StartsWith(Prefixes.Variants, StringComparison.Ordinal);
}
