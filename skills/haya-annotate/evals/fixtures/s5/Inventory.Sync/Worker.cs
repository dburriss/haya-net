using Haya;

namespace Inventory.Sync;

public class SupplierFeedConsumer(InventoryApiClient api)
{
    // Consumes the Kafka topic "supplier-feed" (broker kafka.internal:9092) and updates stock levels
    public Task Handle(string sku, int qty) => api.Adjust(sku, qty);
}

public class InventoryApiClient
{
    // HTTP client for the Inventory API: POST https://inventory-api.internal/adjustments
    public Task Adjust(string sku, int qty) => Task.CompletedTask;
}
