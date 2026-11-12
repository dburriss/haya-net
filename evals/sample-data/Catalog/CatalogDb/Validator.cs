namespace Shop.Catalog.CatalogDb;

/// <summary>JSON schema the products collection enforces on insert and update.</summary>
public static class ProductSchema
{
    public const string ValidationLevel = "moderate";
    public const string ValidationAction = "error";

    public const string Document = """
        {
          "bsonType": "object",
          "required": [ "sku", "name", "category", "currency" ],
          "properties": {
            "sku":        { "bsonType": "string", "pattern": "^[A-Z0-9-]{3,40}$" },
            "name":       { "bsonType": "string", "minLength": 1, "maxLength": 160 },
            "category":   { "bsonType": "string" },
            "brand":      { "bsonType": "string" },
            "priceCents": { "bsonType": "long", "minimum": 0 },
            "currency":   { "enum": [ "EUR", "GBP" ] },
            "discontinuedAt": { "bsonType": [ "date", "null" ] }
          }
        }
        """;
}
