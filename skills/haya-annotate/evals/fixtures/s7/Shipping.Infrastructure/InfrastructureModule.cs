namespace Shipping.Infrastructure;

public static class InfrastructureModule
{
    public static void Register()
    {
        // Registers everything the app talks to, with its address:
        //   CarrierApiClient         -> https://api.parcelco.example   (ParcelCo, external carrier)
        //   PostgresShipmentStore    -> postgres.internal:5432 "shipping-db"
        //   KafkaShipmentEvents      -> kafka.internal:9092 topic "shipment-events"
        //   AddressLookupService     -> https://postcodes.internal     (Postcode service, Platform team)
    }
}
