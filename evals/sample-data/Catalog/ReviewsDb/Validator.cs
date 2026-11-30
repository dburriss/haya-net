namespace Shop.Catalog.ReviewsDb;

public static class ReviewSchema
{
    public const string Document = """
        {
          "bsonType": "object",
          "required": [ "sku", "customerId", "rating", "text", "createdAt", "status" ],
          "properties": {
            "rating":    { "bsonType": "int", "minimum": 1, "maximum": 5 },
            "text":      { "bsonType": "string", "maxLength": 2000 },
            "status":    { "enum": [ "Pending", "Approved", "Held" ] },
            "createdAt": { "bsonType": "date" }
          }
        }
        """;
}
