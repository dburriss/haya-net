namespace Shop.Catalog.CatalogEvents;

/// <summary>JSON shape of the message value. A removal has no value at all.</summary>
public static class ProductChangedSchema
{
    public const string Json = """
        {
          "type": "object",
          "required": [ "sku", "type", "name", "category" ],
          "properties": {
            "sku":         { "type": "string" },
            "type":        { "enum": [ "Updated", "Discontinued" ] },
            "name":        { "type": "string" },
            "brand":       { "type": "string" },
            "category":    { "type": "string" },
            "description": { "type": "string" }
          }
        }
        """;

    public const int SchemaVersion = 1;
}

public record HeaderSpec(string Name, string Meaning);

public static class Headers
{
    public static IReadOnlyList<HeaderSpec> All { get; } = new[]
    {
        new HeaderSpec("schema-version", "Integer; always 1 so far"),
        new HeaderSpec("produced-by", "Name of the service that wrote the message"),
        new HeaderSpec("trace-id", "W3C trace id of the request that caused the change")
    };
}
