namespace Shop.Storefront.ContentCms;

public record RuleViolation(string Field, string Message);

public class HeadlineRules(ContentCmsOptions options)
{
    public IEnumerable<RuleViolation> Check(string headline)
    {
        var text = headline.Trim();
        if (text.Length == 0) yield return new("headline", "A headline is required");
        if (text.Length > options.Publishing.MaxHeadlineLength) yield return new("headline", $"Keep it under {options.Publishing.MaxHeadlineLength} characters");
        if (text.Any(char.IsControl)) yield return new("headline", "Control characters are not allowed");
    }
}

public class BannerDateRules(ContentCmsOptions options)
{
    public IEnumerable<RuleViolation> Check(DateTimeOffset startsAt, DateTimeOffset endsAt, DateTimeOffset now)
    {
        if (endsAt <= startsAt) yield return new("endsAt", "The end must come after the start");
        if (startsAt > now.AddDays(options.Publishing.SchedulingHorizonDays)) yield return new("startsAt", "Too far in the future to schedule");
        if (endsAt < now) yield return new("endsAt", "This banner would already be over");
    }
}

public class ImageUploadRules(MediaOptions options)
{
    public IEnumerable<RuleViolation> Check(string contentType, long length, int widthPixels)
    {
        if (!options.AllowedContentTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            yield return new("file", $"{contentType} images are not accepted");
        if (length > options.MaxUploadBytes)
            yield return new("file", "The image is too large");
        if (widthPixels < options.MinWidthPixels)
            yield return new("file", "The image is too narrow for hero placements");
    }
}

public class TargetUrlRules
{
    private static readonly string[] AllowedHosts = { "www.shop.example", "shop.example", "m.shop.example" };

    public bool IsAllowed(string target)
    {
        if (target.StartsWith('/')) return !target.StartsWith("//");
        return Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps && AllowedHosts.Contains(uri.Host);
    }
}
