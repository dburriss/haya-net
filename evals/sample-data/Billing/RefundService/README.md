# RefundService

Coordinates refunds for the returns flow. A refund request is judged against the refund policy; small refunds go to the
payment gateway straight away, large ones wait for approval from finance. Once the provider has paid the money back,
the matching reversal is posted in the ledger.

## Endpoints

| Method | Path | Notes |
| --- | --- | --- |
| POST | `/refunds` | Returns 201 when done, 202 when waiting for approval, 422 when rejected. |
| GET | `/refunds/approvals` | Finance only. Lists refunds waiting for sign-off. |

## Configuration

Windows and expiry times are in the `Refunds` section of `appsettings.json`; production has its own values in
`appsettings.Production.json`. Feature flags are under `Features`.

## Support notes

A refund stuck in `provider_done` for longer than `StuckAfterMinutes` means the ledger reversal was not confirmed.
`StuckRefundJob` lists them for the on-call to replay.
