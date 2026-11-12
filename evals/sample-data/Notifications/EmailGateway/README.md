# EmailGateway

Sends transactional email on behalf of other services: order confirmations, receipts, invoices and password resets.

## What callers get back

`Accepted`, `Duplicate`, `Suppressed` or `Rejected`. Duplicates and suppressed addresses never reach the provider.

## Configuration

Everything is under `Email` in `appsettings.json`. Production sets a reply-to address, shortens the attachment ceiling, lets
bounces suppress an address a little sooner, and turns sandbox mode off. Sandbox mode is on in the default settings.

## Files

| File | What |
| --- | --- |
| `EmailGateway.cs` | Send flow and the provider client |
| `Domain.cs` | Templates, de-duplication window, suppression list |
| `Attachments.cs` | Size and type limits |
| `Bounces.cs` | Reading the provider's bounce feed and deciding when to suppress |
| `Jobs.cs` | Resend queue and bounce ingest |
