# Orders

Takes customer orders for the web shop. Shoppers use it through the storefront (a separate web app).

- **Orders API**: .NET 10 web API. Places and looks up orders.
- **Orders Worker**: .NET 10 worker. Confirms orders when the payments service reports a settled payment.
- **Orders.Core**: shared class library with the use cases and rules, used by both.

Payments and Warehouse are separate services run by other teams in our organisation. Mail is sent by an external
vendor, Postmark, through the Notifications service.
