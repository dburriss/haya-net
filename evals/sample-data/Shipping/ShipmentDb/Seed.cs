namespace Shop.Shipping.ShipmentDb;

/// <summary>Rows for local and test databases only.</summary>
public static class ShipmentSeed
{
    public static IEnumerable<string> Statements()
    {
        yield return "insert into shipments (id, order_id, status, carrier, tracking_number, weight_grams) values (gen_random_uuid(), 'ORD-0000001', 'Booked', 'PostNl', '3SDEVC0000001', 850) on conflict do nothing;";
        yield return "insert into shipments (id, order_id, status, carrier, tracking_number, weight_grams) values (gen_random_uuid(), 'ORD-0000002', 'Delivered', 'Dhl', 'JVGL0000000002', 12400) on conflict do nothing;";
        yield return "insert into shipments (id, order_id, status, carrier, tracking_number, weight_grams) values (gen_random_uuid(), 'ORD-0000003', 'Exception', 'Dhl', 'JVGL0000000003', 31000) on conflict do nothing;";
    }

    [Obsolete("The label column moved to the carrier booking table.")]
    public const string LegacyLabelColumn = "label_url";
}
