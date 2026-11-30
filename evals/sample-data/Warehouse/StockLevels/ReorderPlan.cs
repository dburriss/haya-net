namespace Shop.Warehouse.StockLevels;

public enum SupplierClass { Domestic, European, Overseas }

public static class DemandWindow
{
    // Sales are averaged over the last four weeks.
    public const int Weeks = 4;
    public const int Days = Weeks * 7;
}

public static class SupplierLead
{
    public static int Days(SupplierClass supplier) => supplier switch
    {
        SupplierClass.Domestic => 3,
        SupplierClass.European => 7,
        _ => 5 * 7
    };
}

public static class SafetyBuffer
{
    public const int Percent = 20;
}

public static class MinimumOrder
{
    public const int Units = 100;
}

public static class PackRounding
{
    public static int RoundUp(int units, int packSize) => (units + packSize - 1) / packSize * packSize;
}

/// <summary>How many units to ask the supplier for so that stock lasts through the lead time plus a safety margin.</summary>
public static class ReorderQuantity
{
    public static int For(int soldInWindow, int onHand, int onOrder, SupplierClass supplier, int packSize)
    {
        var perDay = soldInWindow / DemandWindow.Days;
        var cover = perDay * SupplierLead.Days(supplier) * (100 + SafetyBuffer.Percent) / 100;
        var need = cover - onHand - onOrder;
        if (need <= 0) return 0;

        return Math.Max(PackRounding.RoundUp(need, packSize), MinimumOrder.Units);
    }
}
