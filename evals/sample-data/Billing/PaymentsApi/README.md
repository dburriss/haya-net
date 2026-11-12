# PaymentsApi

Front door for card payments. Checkout posts a payment request with a token and an amount in cents; we validate it,
run the extra customer authentication step when the amount calls for it, and hand it to the payment gateway.

## Endpoints

| Method | Path | Notes |
| --- | --- | --- |
| POST | `/payments` | Body `PaymentRequest`. Safe to retry with the same `IdempotencyKey`. |
| GET | `/healthz` | Database and sweeper status. 503 when either is unhealthy. |

## Configuration

See `appsettings.json`. `appsettings.Production.json` overrides the limits and upstream URLs for the production cluster.
Feature flags live under `Features` and are read through `PaymentFeatures`.

## Running locally

```
dotnet run
curl -XPOST localhost:5080/payments -d '{"token":"tok_visa_4242","amountCents":1999,"idempotencyKey":"chk-b-1"}'
```

Attempts are written to the `payment_attempts` table (see `AttemptStore`). A sweeper closes attempts that have been
`started` for too long. Dashboards: "Billing / Payments" in Grafana. On-call: #billing-oncall.
