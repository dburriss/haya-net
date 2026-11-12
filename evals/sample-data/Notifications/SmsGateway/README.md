# SmsGateway

Single entry point for texts to customers. Other teams post a request, the gateway decides whether and when it may go
out, and hands it to the SMS provider.

## Request categories

- Transactional (order updates, delivery slots) go out straight away.
- Promotional texts are held during quiet hours and limited per phone number per day.

## Configuration

Everything is under `Sms`. The quiet hours shown in `appsettings.json` are what the status page prints for operators.
Changing them there does not change enforcement; the rule lives in `Domain.cs`.

Production has dry run switched off and keeps the ledger for 30 days. `DryRun` is on in the default settings so local
runs never reach the provider.

## Ledger

Every decision is appended to a JSON-lines file per day (`sms-yyyyMMdd.jsonl`) in the configured directory.
