# ReviewsApi

Customer reviews for products. Experimental: it runs behind a flag on a handful of categories.

## Endpoints

- `GET /products/{sku}/reviews` returns the newest approved reviews.
- `GET /products/{sku}/rating` returns the number of reviews and the displayed average.

Writes arrive through the review form on the storefront and go through the same rules as everything else: length, one
review per customer and product, moderation for links.

## Configuration

Production has voting switched off until the abuse checks are in place, and a lower daily allowance than development.
Display settings (snippet length, pinning) are cosmetic and can be changed without a release.
