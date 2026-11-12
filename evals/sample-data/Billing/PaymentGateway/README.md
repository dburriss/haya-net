# PaymentGateway

Single place that talks to card providers. Other Billing services ask it to authorise, capture or refund a card payment;
it decides which provider takes the call and keeps authorisation ids in the form `{network}:{provider id}` so a later
capture or refund goes back to the same provider.

## Providers

- Stripe is the primary provider.
- Visa direct is the fallback when Stripe is unavailable.

Credentials and URLs are in `appsettings.json`; production overrides are in `appsettings.Production.json`. Webhooks from
Stripe are verified with `WebhookVerifier` before they touch a charge row.

## Operations

- Nightly reconciliation compares the settlement file to the `charges` table (see `ReconciliationJob`).
- Fee estimates for finance come from `FeeCalculator`; the numbers are in the `Fees` section.
- Provider status is tracked in-process and surfaced on the health endpoint.

## Tables

`charges(charge_ref, order_id, amount_cents, network, status, updated_at)`.
