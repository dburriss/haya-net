# Payments

Part of the Ordering platform, owned by the **Ordering Team**.

| Service | What it is | Repo | Tier |
| --- | --- | --- | --- |
| PaymentsApi (`Example`) | Public payments API, .NET 10 / ASP.NET Core | org/payment-api | 1 |
| ReceiptWorker (`Example.Worker`) | Sends a receipt once an order is paid, .NET 10 worker service | org/receipt-worker | 2 |

## Who we talk to
- **Checkout** (Checkout Team, `org/checkout-api`, TypeScript) calls the PaymentsApi over HTTPS to request a payment.
- **Visa** processes card payments (external, HTTPS).
- **Shipping Service** (Shipping Team, `org/shipping-service`) is told over MQTT to ship a paid order.
- Payments are announced to the ReceiptWorker over MQTT.
