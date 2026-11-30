namespace Shop.Catalog.PricingService;

public record RpcMethod(string Name, Func<PricingServiceRequest, Task<PricingServiceResponse>> Invoke);

/// <summary>The gRPC surface: pricing.Pricing/PriceBasket.</summary>
public static class PricingEndpoints
{
    public const string ServiceName = "pricing.Pricing";

    public static IReadOnlyList<RpcMethod> Map(PricingService service) => new[]
    {
        new RpcMethod($"{ServiceName}/PriceBasket", service.PriceBasket)
    };
}
