namespace Orders.Core;

public class OrderPricing
{
    // Bulk discount: 5% off from 10 units, 10% off from 50. The one place order totals are decided.
    public decimal Total(string sku, int qty)
    {
        var unit = 10m;
        var discount = qty >= 50 ? 0.10m : qty >= 10 ? 0.05m : 0m;
        return unit * qty * (1 - discount);
    }
}
