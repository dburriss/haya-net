namespace Shop.Warehouse.StockReservation;

public static class ReservationExtensions
{
    public static int TotalUnits(this IReadOnlyDictionary<string, int> quantities) => quantities.Values.Sum();

    public static IEnumerable<StockHold> Active(this IEnumerable<StockHold> holds, DateTimeOffset now) =>
        holds.Where(h => !h.IsExpired(now));

    public static IEnumerable<IGrouping<string, StockHold>> ByOrder(this IEnumerable<StockHold> holds) =>
        holds.GroupBy(h => h.OrderId);

    public static string Fingerprint(this StockReservationRequest request)
    {
        var lines = request.Quantities.OrderBy(q => q.Key, StringComparer.Ordinal).Select(q => $"{q.Key}={q.Value}");
        return $"{request.OrderId}|{string.Join(",", lines)}";
    }
}
