# OrderTracking

The service behind the "where is my parcel" page and the customer service tracking screen.

## What it does

- Looks up the shipment of an order and, when the stored status is old enough, asks the carrier gateway for new scans.
- Turns carrier scan codes into text a customer can read (`ScanCodes.cs`).
- Estimates the earliest delivery date.
- Protects tracking pages with the delivery postal code (`Access.cs`).

## Configuration

Settings are under `Tracking`. Production sends delay notices to customers sooner than the default, reads from the
replica, and runs the backfill job to pick up shipments that were never polled.

## Notes

- Carrier scans are trimmed to the most recent ones before they are shown.
- Unknown scan codes are ignored in timelines; they raise `ScanFormatException` if decoded directly.
