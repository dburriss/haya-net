# CatalogApi

Read API for the product catalog. It serves single products and category listings to the storefront and to the mobile apps.

## What it does

- `GET /products/{id}` returns one product with its price and stock position.
- `GET /categories/{category}?page=&size=&sort=` returns a page of products.

Prices come from the pricing service and stock from the warehouse. Neither is stored here: the product documents live in
the product database and nothing else is written by this service.

## Running locally

```
dotnet run --project CatalogApi
```

You need a MongoDB with the `catalog` database. Pricing and stock can be pointed at the test environment in
`appsettings.json`.

## Configuration

Everything is in `appsettings.json`; `appsettings.Production.json` overrides it. The interesting sections are
`ProductCache`, `Browse`, `HttpCaching` and `Flags`.

## Things that have bitten us

- Product ids in old newsletters use the `/p/12345-name` form. See `Legacy.cs`.
- The product cache is per instance. After a bulk price change, wait for the TTL or restart.
