using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Shop.Storefront.WebShop;

public static class StorefrontTelemetry
{
    public const string MeterName = "Shop.Storefront.WebShop";

    public static readonly ActivitySource Source = new(MeterName);
    private static readonly Meter Meter = new(MeterName, "1.0");

    public static readonly Counter<long> PagesRendered = Meter.CreateCounter<long>("webshop.pages.rendered");
    public static readonly Counter<long> BasketAdds = Meter.CreateCounter<long>("webshop.basket.adds");
    public static readonly Counter<long> CheckoutsBlocked = Meter.CreateCounter<long>("webshop.checkout.blocked");
    public static readonly Histogram<double> UpstreamSeconds = Meter.CreateHistogram<double>("webshop.upstream.seconds", "s");

    public static Activity? StartOperation(string name) => Source.StartActivity(name);

    public static async Task<T> Timed<T>(string upstream, Func<Task<T>> call)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await call();
        }
        finally
        {
            UpstreamSeconds.Record(Stopwatch.GetElapsedTime(started).TotalSeconds, new KeyValuePair<string, object?>("upstream", upstream));
        }
    }
}
