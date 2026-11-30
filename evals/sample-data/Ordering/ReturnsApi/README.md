# ReturnsApi

Experimental service for customer returns. It checks the order was delivered, applies the return policy, asks the
refund service to pay the customer back and tells the old ERP so finance has the return on its books.

## Status

Running on .NET 8 while the rest of Ordering moved to 10; it is scheduled to follow once the label provider
integration is done. Not yet on the on-call rota (tier 3).

## Notes for whoever touches this next

- The ERP call is best effort. A failure there is not allowed to undo a refund.
- `appsettings.Production.json` enables prepaid labels; the base file is for dev.
- Return ids are `ret-{orderId}`, so asking twice for the same order is harmless.

## Local development

```
dotnet run --project ReturnsApi
```
