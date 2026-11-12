# Shipping facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Shipping/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| SHP-01 | When does an order miss the day's collection? | Orders placed at or after 16:00 Amsterdam time go to the next day. Sundays are skipped | ShipmentApi/Domain.cs:27 | DispatchCalendar.CutOff, DispatchCalendar.CollectionFor (line 29) |
| SHP-02 | How is the parcel weight sent to the carrier rounded? | Rounded up to the next 100 g, which is a 0.1 kg step (`Math.Ceiling` of grams / 100, then / 10) | ShipmentApi/Domain.cs:45 | Parcel.BillableWeightKg |
| SHP-03 | What happens to an order event the service cannot read? | It is committed and skipped: `Poll` returns null and the event is not retried, so it cannot block the partition | ShipmentApi/ShipmentApi.cs:164 | OrderEventsClient.Poll (the parse is OrderPlacedParser.TryParse) |
| SHP-04 | When does a parcel go with DHL instead of PostNL? | Only domestic (NL) parcels up to 30 kg go to PostNL. Heavier parcels, and any parcel to another country, go to DHL | CarrierGateway/Domain.cs:13 | CarrierRouting.HeavyParcelKg, CarrierRouting.Choose (line 15) |
| SHP-05 | How many attempts does a DHL booking get when DHL is busy? | 3 attempts. HTTP 429, 503 and 504 are retried with a 500 ms step that grows with each attempt | CarrierGateway/CarrierGateway.cs:59 | DHLClient.MaxAttempts, DHLClient.BookParcel (retry at line 73) |
| SHP-06 | If DHL fails, which parcels can move to PostNL? | Only domestic parcels up to 30 kg. Any other failure is rethrown to the caller | CarrierGateway/Domain.cs:22 | CarrierRouting.FallbackFor, CarrierGateway.Book |
| SHP-07 | How often does tracking ask the carrier for a new scan? | At most every 15 minutes per parcel. In between, the stored status is returned | OrderTracking/Domain.cs:13 | TrackingPolicy.PollEvery, TrackingPolicy.PollDue |
| SHP-08 | How is the earliest delivery date worked out? | 2 delivery days counted from the shipping day, with Sundays not counted | OrderTracking/Domain.cs:30 | DeliveryEstimate.DeliveryDays, DeliveryEstimate.EarliestFrom (line 33) |
| SHP-09 | What happens when the carrier is slow to answer a tracking request? | After 4 seconds the poll times out, and the last stored status is returned with `IsStale = true` | OrderTracking/OrderTracking.cs:40 | CarrierGatewayClient.Patience (line 102), OrderTracking.Track |
| SHP-10 | Which shipment states does the database accept? | Created, Booked, Ready, Collected, Delivered and Exception. Any other value is refused by the check constraint `shipments_status_known` | ShipmentDb/ShipmentDb.cs:35 | ShipmentDb.Migrations |
