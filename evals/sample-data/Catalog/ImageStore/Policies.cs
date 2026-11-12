namespace Shop.Catalog.ImageStore;

public record BucketPolicy(bool Versioning, bool BlockPublicAccess, string Encryption, string Region);

public static class BucketSettings
{
    public static BucketPolicy Production { get; } = new(Versioning: true, BlockPublicAccess: true, Encryption: "aws:kms", Region: "eu-central-1");

    public static BucketPolicy Development { get; } = new(Versioning: false, BlockPublicAccess: true, Encryption: "AES256", Region: "eu-west-1");
}

public record CorsRule(string Origin, IReadOnlyList<string> Methods, int MaxAgeSeconds);

public static class Cors
{
    public static IReadOnlyList<CorsRule> Rules { get; } = new[]
    {
        new CorsRule("https://www.shop.example", new[] { "GET", "HEAD" }, 3600),
        new CorsRule("https://admin.shop.example", new[] { "GET", "HEAD", "PUT" }, 600)
    };
}
