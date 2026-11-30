# CheckoutApi

Takes a basket and a payment token from the browser and turns them into an order: validate, ask OrderService for a
quote, run the fraud check, take the payment, then create the order.

## Outcomes

| Status | Meaning | HTTP |
| --- | --- | --- |
| Completed | order created | 201 |
| NeedsStepUp | the customer must authenticate with their bank | 402 |
| Declined | fraud screening or the payment provider said no | 409 |
| Invalid | the request itself was wrong | 400 |

## Configuration

`Checkout` section of `appsettings.json`. The production file raises the payment timeout because the provider's
3-D Secure round trip is slower from our network.

## Local development

```
dotnet run --project CheckoutApi
```

The three downstream URLs in `Downstream` can point at the team's shared dev environment.
