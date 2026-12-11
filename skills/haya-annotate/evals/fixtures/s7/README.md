# Shipping

Creates shipments for the web shop's orders and tracks them until delivery.

- **Shipping API**: the one app, a .NET 10 web API. Warehouse operators create and look up shipments through the
  Warehouse Portal, and the storefront checkout asks it for delivery rates. It also consumes carrier status updates.
- Layers: `Shipping.Api` (HTTP and message entry points, startup), `Shipping.Application` (use cases),
  `Shipping.Domain` (rules), `Shipping.Infrastructure` (clients, database, broker).

ParcelCo is the external carrier whose API we call for rates and labels. The Storefront is another team's web app
inside our organisation. Status updates arrive on the Kafka topic "carrier.status-updated" and we publish
"shipment-events" on Kafka. The database is Postgres "shipping-db".
