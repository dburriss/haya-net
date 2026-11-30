# OrdersDb

Schema of the Ordering team's primary Postgres database. Migrations are plain SQL in version order and applied by the
deploy pipeline; a version is never edited once it has reached production.

- `orders` and `order_lines` hold the order and its lines.
- `order_requests` makes order creation idempotent per basket.
- Reporting and the account pages read from the separate view database, not from here.
