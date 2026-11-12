# MobileBff

Backend for the iOS and Android apps. Reshapes what the catalogue, checkout, sign-in and tracking services return so the apps
make one call per screen and download as little as possible.

## Endpoints

| Route | Purpose |
| --- | --- |
| `GET /products?category=` | Compact product summaries |
| `POST /sessions` | Sign in |
| `POST /orders` | Place an order |
| `GET /parcels/{orderId}` | Parcel progress card |

Every request carries `X-App-Version` and `X-Device-Id`. Old app builds get a 426.

## Configuration

See `appsettings.json`. Feature flags live under `MobileBff:Flags`; production overrides are in `appsettings.Production.json`.

## Notes

- The product list is cached in memory per instance, so two instances can briefly disagree.
- Rate limits are per device, not per IP: users behind one carrier gateway must not throttle each other.
