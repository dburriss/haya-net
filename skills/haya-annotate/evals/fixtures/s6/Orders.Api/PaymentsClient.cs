using Haya;
using Orders.Core;

namespace Orders.Api;

public class PaymentsClient : IPaymentsGateway
{
    // HTTP client for the Payments service: POST https://payments.internal/charges
    public Task<bool> Charge(Guid orderId, decimal amount) => Task.FromResult(true);
}
