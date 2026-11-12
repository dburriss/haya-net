using Confluent.Kafka;

namespace Shop.Analytics.EventCollector;

public static class CollectorExtensions
{
    public static IEnumerable<IReadOnlyList<T>> InChunks<T>(this IReadOnlyList<T> source, int size)
    {
        for (var i = 0; i < source.Count; i += size)
            yield return source.Skip(i).Take(size).ToList();
    }

    public static string Describe(this ConsumeResult<string, string> result) =>
        $"{result.Topic}[{result.Partition}]@{result.Offset}";

    public static string Truncate(this string text, int max) => text.Length <= max ? text : text[..max] + "...";

    public static bool IsBlank(this string? text) => string.IsNullOrWhiteSpace(text);

    public static long ToEpochMillis(this DateTimeOffset at) => at.ToUnixTimeMilliseconds();

    public static IEnumerable<T> WhereNotNull<T>(this IEnumerable<T?> source) where T : class => source.Where(x => x is not null)!;
}
