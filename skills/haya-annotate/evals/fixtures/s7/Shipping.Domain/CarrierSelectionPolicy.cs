namespace Shipping.Domain;

public class CarrierSelectionPolicy
{
    // Picks the carrier: cheapest rate, except parcels over 30 kg always go freight and next-day beats price for
    // orders flagged urgent. The one place carrier choice is decided; changing it changes every delivery cost.
    public Rate Choose(IReadOnlyList<Rate> rates, decimal kg, bool urgent) =>
        kg > 30 ? rates.First(r => r.Carrier == "Freight")
        : urgent ? rates.OrderBy(r => r.Days).ThenBy(r => r.Price).First()
        : rates.OrderBy(r => r.Price).First();
}
