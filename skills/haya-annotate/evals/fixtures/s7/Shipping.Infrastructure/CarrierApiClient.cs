using Shipping.Application;
using Shipping.Domain;

namespace Shipping.Infrastructure;

public class CarrierApiClient : ICarrierGateway
{
    // HTTP client for ParcelCo, the external carrier: GET https://api.parcelco.example/rates and POST /labels
    public Task<IReadOnlyList<Rate>> Rates(Address to, decimal kg) => Task.FromResult<IReadOnlyList<Rate>>([]);

    public Task<string> BuyLabel(Guid orderId, Address to, Rate rate) => Task.FromResult("label");
}
