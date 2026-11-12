namespace Shop.Catalog.SupplierFeed;

/// <summary>File naming of the FTP drop that was used before the SFTP outbound folder.</summary>
public static class FtpDropNames
{
    [Obsolete("The FTP drop was closed. Names are only parsed when an old file is re-sent by hand.")]
    public static DateOnly? DateOf(string name)
    {
        // supplier_YYYYMMDD.csv
        var stem = Path.GetFileNameWithoutExtension(name);
        return stem.Length == 17 && DateOnly.TryParseExact(stem[9..], "yyyyMMdd", out var date) ? date : null;
    }
}
