# InvoiceWorker

Background worker that turns order events into invoices. It reads `OrderPlaced` events from the order stream, checks in the
ledger that the money has actually been captured, builds the invoice and emails it to the customer.

## How it flows

1. Poll the order events topic.
2. Ask the ledger what was booked for the order.
3. If captured money covers the order total, build the invoice and send it. Otherwise leave the event uncommitted.
4. Commit the offset.

Events that keep coming back are counted by `PoisonTracker` and parked on the dead letter topic after `MaxDeliveries`.

## Configuration

`appsettings.json` has local development values. Production has a different consumer group and broker list in
`appsettings.Production.json`. Run exactly one consumer group per environment or invoices are produced twice.

## Reports

`VatRates` and `InvoiceMapper.ToSnapshot` feed the accountants' monthly and quarterly exports.
