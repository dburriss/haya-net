# ShipmentApi

Creates a shipment for every order, books it with a carrier through the carrier gateway, and moves it through its
states as the warehouse and the carriers report progress.

## States

Created, Booked, Ready, Collected, Delivered and Exception. Which moves are allowed is `StatusMachine`.

## Inputs

- `POST shipments` from the storefront.
- `POST shipments/picked` from the picking app on the warehouse floor.
- The order event stream. The consumer group is configured per environment, see `OrderEvents:GroupId`.

## Configuration

Settings are under `Shipments`. Production turns on public holiday skipping and automatic retry of shipments in Exception,
and uses its own consumer group so that a staging copy cannot steal partitions.

## Monitoring

The detector in `Jobs.cs` raises an event for shipments that stay Booked for too long. The dispatch board check goes red when
too many shipments are in Exception.
