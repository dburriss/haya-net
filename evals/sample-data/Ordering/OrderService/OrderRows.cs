using Npgsql;

namespace Shop.Ordering.OrderService;

public static class OrderRowMapper
{
    public static IEnumerable<NpgsqlParameter> Parameters(Order order)
    {
        yield return new NpgsqlParameter("id", order.Id);
        yield return new NpgsqlParameter("customer", order.CustomerId);
        yield return new NpgsqlParameter("status", order.Status.ToString());
        yield return new NpgsqlParameter("currency", order.Currency);
        yield return new NpgsqlParameter("total", (long)(order.Total * 100m));
    }

    public static Order Read(NpgsqlDataReader reader) =>
        new(
            reader.GetFieldValue<string>(0),
            reader.GetFieldValue<string>(1),
            reader.GetFieldValue<string>(2),
            Enum.Parse<OrderStatus>(reader.GetFieldValue<string>(3)),
            Array.Empty<OrderLine>(),
            reader.GetFieldValue<long>(4) / 100m,
            reader.GetFieldValue<int>(5));
}
