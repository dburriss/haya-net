using Npgsql;

namespace Shop.Billing.InvoiceWorker;

public class InvoiceRepository(NpgsqlDataSource dataSource)
{
    private const string Insert = """
        insert into invoices (number, order_id, customer_id, gross_cents, vat_cents, currency, issued_on, sent_at)
        values (@number, @order, @customer, @gross, @vat, @currency, @issued, null)
        on conflict (number) do nothing
        """;

    private const string MarkSent = "update invoices set sent_at = now() where number = @number and sent_at is null";

    private const string ByOrder = "select number, order_id, customer_id, gross_cents, vat_cents, currency, issued_on from invoices where order_id = @order";

    private const string Unsent = "select number from invoices where sent_at is null and issued_on < @before order by issued_on limit 100";

    public async Task<bool> Add(Invoice invoice)
    {
        var cmd = dataSource.CreateCommand(Insert);
        cmd.Parameters.Add(new NpgsqlParameter("number", invoice.Number));
        cmd.Parameters.Add(new NpgsqlParameter("order", invoice.OrderId));
        cmd.Parameters.Add(new NpgsqlParameter("customer", invoice.CustomerId));
        cmd.Parameters.Add(new NpgsqlParameter("gross", invoice.GrossCents));
        cmd.Parameters.Add(new NpgsqlParameter("vat", invoice.VatCents));
        cmd.Parameters.Add(new NpgsqlParameter("currency", invoice.Currency));
        cmd.Parameters.Add(new NpgsqlParameter("issued", invoice.IssuedOn));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> MarkAsSent(string number)
    {
        var cmd = dataSource.CreateCommand(MarkSent);
        cmd.Parameters.Add(new NpgsqlParameter("number", number));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<IReadOnlyList<Invoice>> ForOrder(string orderId)
    {
        var cmd = dataSource.CreateCommand(ByOrder);
        cmd.Parameters.Add(new NpgsqlParameter("order", orderId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var invoices = new List<Invoice>();
        while (await reader.ReadAsync())
            invoices.Add(new Invoice(reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2),
                reader.GetFieldValue<long>(3), reader.GetFieldValue<long>(4), reader.GetFieldValue<string>(5), reader.GetFieldValue<DateTimeOffset>(6)));
        return invoices;
    }

    public async Task<IReadOnlyList<string>> UnsentBefore(DateTimeOffset before)
    {
        var cmd = dataSource.CreateCommand(Unsent);
        cmd.Parameters.Add(new NpgsqlParameter("before", before));
        await using var reader = await cmd.ExecuteReaderAsync();
        var numbers = new List<string>();
        while (await reader.ReadAsync()) numbers.Add(reader.GetFieldValue<string>(0));
        return numbers;
    }
}
