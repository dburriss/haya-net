using System.Text;

namespace Shop.Catalog.SupplierFeed;

public static class FeedText
{
    /// <summary>Suppliers send UTF-8 most nights, but one exporter still writes Windows-1252. Invalid UTF-8 is read as Latin-1.</summary>
    public static string Decode(byte[] file)
    {
        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(file).TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(file);
        }
    }

    public static IReadOnlyList<string> Columns(string firstLine) =>
        firstLine.Split(',', StringSplitOptions.TrimEntries).Select(c => c.ToLowerInvariant()).ToList();
}
