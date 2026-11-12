using System.Security.Cryptography;
using System.Text;

namespace Shop.Catalog.SupplierFeed;

public record Verdict(bool Accepted, string? Reason)
{
    public static readonly Verdict Ok = new(true, null);
    public static Verdict Refuse(string reason) => new(false, reason);
}

public class FeedGate
{
    private const int MaxBytes = 25 * 1024 * 1024;
    private const string Header = "sku,name,category,price,currency";

    public Verdict Check(byte[] file)
    {
        if (file.Length == 0) return Verdict.Refuse("The file is empty");
        if (file.Length > MaxBytes) return Verdict.Refuse("The file is larger than 25 MB");

        var firstLine = Encoding.UTF8.GetString(file, 0, Math.Min(file.Length, 200)).Split('\n')[0].Trim();
        return firstLine.Equals(Header, StringComparison.OrdinalIgnoreCase)
            ? Verdict.Ok
            : Verdict.Refuse("The first line is not the expected column header");
    }
}

public static class Fingerprint
{
    // Hashed without carriage returns: a file that was opened and saved on Windows is still the same file.
    public static string Of(byte[] file)
    {
        var text = Encoding.UTF8.GetString(file).Replace("\r\n", "\n");
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    }
}

public class Inbox(string directory)
{
    private static readonly TimeSpan KeepFor = TimeSpan.FromDays(14);

    public bool Has(string fingerprint) => File.Exists(PathFor(fingerprint));

    public async Task Keep(string fingerprint, byte[] file)
    {
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(PathFor(fingerprint), file);
    }

    public void Purge(DateTimeOffset now)
    {
        if (!Directory.Exists(directory)) return;
        foreach (var path in Directory.GetFiles(directory, "*.csv"))
            if (now - File.GetCreationTimeUtc(path) > KeepFor) File.Delete(path);
    }

    private string PathFor(string fingerprint) => Path.Combine(directory, $"{fingerprint}.csv");
}
