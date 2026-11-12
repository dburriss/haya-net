namespace Shop.Catalog.ImageService;

public record DeliveryHealth(bool BucketReachable, bool EncoderLoaded);

public class DeliveryProbe
{
    public string Summary(DeliveryHealth health) => (health.BucketReachable, health.EncoderLoaded) switch
    {
        (true, true) => "ok",
        (false, _) => "bucket unreachable",
        (_, false) => "encoder not loaded"
    };
}
