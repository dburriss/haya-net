namespace Shop.Warehouse.PickingApp;

[Obsolete("Paper pick slips are gone; labels come from LabelFormatter.")]
public static class PaperSlip
{
    public static string Header(string orderId) => $"=== {orderId} ===";
}

public static class LegacyBayCodes
{
    /// <summary>Older shelves are labelled A1..Z9. Maps them onto the aisle number of the current layout.</summary>
    public static int AisleOf(string code) => char.ToUpperInvariant(code[0]) - 'A' + 1;
}
