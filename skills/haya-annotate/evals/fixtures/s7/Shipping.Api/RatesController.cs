using Shipping.Application;
using Shipping.Domain;
using Shipping.Infrastructure;

namespace Shipping.Api;

public class RatesController(ICarrierGateway carrier, AddressLookupService lookup)
{
    // GET /rates: called by the Storefront checkout to show delivery options. No use case behind it: this
    // controller completes a partial address, asks the carrier, drops options slower than 5 days and
    // adds a 2.50 handling fee to each, all inline.
    public async Task<IReadOnlyList<Rate>> Get(string postalCode, string country, decimal kg)
    {
        var to = await lookup.Complete(postalCode, country);
        if (to is null) return [];
        var rates = await carrier.Rates(to, kg);
        return rates.Where(r => r.Days <= 5).Select(r => r with { Price = r.Price + 2.50m }).ToList();
    }
}
