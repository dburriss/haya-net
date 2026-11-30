namespace Shop.Identity.ProfileApi;

public record AvatarUpload(string ContentType, byte[] Bytes);

public record AvatarInfo(string UserId, string StorageKey, int Width, int Height, long Size);

/// <summary>Checks an uploaded picture before it is stored.</summary>
public class AvatarGuard(AvatarOptions options)
{
    // Used when no configuration is supplied (unit tests, local runs).
    public const long DefaultMaxBytes = 1024 * 1024;

    public static AvatarGuard WithDefaults() => new(new AvatarOptions { MaxBytes = DefaultMaxBytes });

    public void Check(AvatarUpload upload)
    {
        if (!options.AllowedTypes.Contains(upload.ContentType, StringComparer.OrdinalIgnoreCase))
            throw new AvatarRejectedException($"{upload.ContentType} is not an accepted picture type");
        if (upload.Bytes.LongLength > options.MaxBytes)
            throw new AvatarRejectedException($"Picture is larger than {options.MaxBytes / 1024} KiB");
        if (upload.Bytes.Length == 0)
            throw new AvatarRejectedException("Picture is empty");
    }

    public static string StorageKey(string userId, string contentType) =>
        $"avatars/{userId[..Math.Min(2, userId.Length)]}/{userId}.{(contentType == "image/png" ? "png" : "jpg")}";
}

public static class ImageSizing
{
    public static (int Width, int Height) FitWithin(int width, int height, int maxEdge)
    {
        if (width <= maxEdge && height <= maxEdge) return (width, height);
        var scale = (double)maxEdge / Math.Max(width, height);
        return ((int)Math.Round(width * scale), (int)Math.Round(height * scale));
    }
}
