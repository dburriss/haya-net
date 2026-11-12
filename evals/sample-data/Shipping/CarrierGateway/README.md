# CarrierGateway

Books parcels with DHL and PostNL on behalf of the shipment service and answers tracking polls from order tracking.

## Carriers

| Carrier | Used for |
| --- | --- |
| PostNL | Domestic parcels that fit the standard network |
| DHL | Everything else, and the fallback when PostNL cannot take a label |

Choosing between them is `CarrierRouting` in `Domain.cs`. The rate estimates on the order screen come from
`RateCard` in `Rates.cs`; the carriers' own invoices are the source of truth.

## Configuration

`appsettings.json` points at the carrier sandboxes. Production switches to the live endpoints, ZPL labels for the thermal
printers and a higher fuel surcharge. API keys are read from the secret store under the name in `ApiKeyName`.

## Labels

Links are kept for reprints and dropped before the carrier's seven day expiry. See `Labels.cs`.
