using System.Text;

namespace Shop.Storefront.WebShop;

public static class StringExtensions
{
    public static string Truncate(this string value, int max) => value.Length <= max ? value : value[..max].TrimEnd() + "…";

    public static string ToUrlSlug(this string value)
    {
        var sb = new StringBuilder(value.Length);
        var lastDash = true;
        foreach (var ch in value.ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch)) { sb.Append(ch); lastDash = false; }
            else if (!lastDash) { sb.Append('-'); lastDash = true; }
        }
        return sb.ToString().Trim('-');
    }

    public static string MaskEmail(this string email)
    {
        var at = email.IndexOf('@');
        return at <= 1 ? email : email[0] + new string('*', at - 1) + email[at..];
    }
}

public static class EnumerableExtensions
{
    public static IEnumerable<IReadOnlyList<T>> InPagesOf<T>(this IEnumerable<T> source, int size)
    {
        var page = new List<T>(size);
        foreach (var item in source)
        {
            page.Add(item);
            if (page.Count < size) continue;
            yield return page;
            page = new List<T>(size);
        }
        if (page.Count > 0) yield return page;
    }

    public static IEnumerable<T> WhereNotNull<T>(this IEnumerable<T?> source) where T : class => source.Where(x => x is not null)!;
}

public static class DateExtensions
{
    public static bool IsWithin(this DateTimeOffset value, DateTimeOffset reference, TimeSpan window) => (reference - value).Duration() <= window;

    public static string ToDeliveryDay(this DateTimeOffset value) =>
        value.DayOfWeek == DayOfWeek.Sunday ? value.AddDays(1).ToString("dddd d MMMM") : value.ToString("dddd d MMMM");
}
