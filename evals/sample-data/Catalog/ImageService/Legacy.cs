namespace Shop.Catalog.ImageService;

/// <summary>The old size names used by templates written before widths were requested directly.</summary>
public static class LegacySizeNames
{
    [Obsolete("Ask for a width. These names are only kept for the 2020 email templates.")]
    public static int WidthOf(string name) => name switch
    {
        "thumb" => 100,
        "small" => 240,
        "medium" => 500,
        "large" => 1000,
        _ => 500
    };

    public static bool IsLegacy(string name) => name is "thumb" or "small" or "medium" or "large";
}
