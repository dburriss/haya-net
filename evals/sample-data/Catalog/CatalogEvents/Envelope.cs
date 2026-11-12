namespace Shop.Catalog.CatalogEvents;

public record ChangeType(string Name, string Description);

public record ProductChangedEnvelope(string Sku, string Type, string Name, string Brand, string Category, string Description);
