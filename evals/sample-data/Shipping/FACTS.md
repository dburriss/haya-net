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
| SHP-11 | Which postal codes get the island surcharge on a quote? | Domestic parcels whose postal code starts with 88, 89, 91 or 96. They add the remote-area surcharge to the fuel surcharge | CarrierGateway/Rates.cs:9 | RemoteAreaPrefixes, RateCard.IsRemote (line 16) |
| SHP-12 | What divisor turns box dimensions into chargeable weight on a running instance? | 5000. The setting in appsettings.json wins over the code default of 4000, and production does not override it | CarrierGateway/appsettings.json:13 | RateOptions.VolumetricDivisor, RateCard.ChargeableKg |
| SHP-13 | How long are label links kept for reprints? | 6 days, one day short of the carrier's own expiry; after that the label has to be booked again | CarrierGateway/Labels.cs:8 | LabelCache.Lifetime, LabelCache.Find |
| SHP-14 | Can a shipment in a problem state go straight to ready for collection? | No. From Exception the only allowed next state is Booked; Delivered has no next state | ShipmentApi/StatusMachine.cs:12 | StatusMachine.Allowed, StatusMachine.CanMove |
| SHP-15 | When does a parcel need paperwork for customs? | When the destination country is not one of the 27 EU member states; without a declaration the request fails with 422 | ShipmentApi/Customs.cs:14 | CustomsRules.RequiresDeclaration (EuCountries at line 8), CustomsRules.EnsureDeclared (line 18) |
| SHP-16 | Which consumer group reads the order events in production? | `shipping.shipment-api.prod`. The code default is `shipment-api` and appsettings.json uses `shipment-api-dev` | ShipmentApi/appsettings.Production.json:12 | OrderEventOptions.GroupId (Shipments:OrderEvents:GroupId) |
| SHP-17 | How long can a shipment sit in Booked in production before an alert is raised? | 30 hours. The shared appsettings.json says 24; the 36 hour constant is used only if the setting is 0 or less | ShipmentApi/appsettings.Production.json:15 | MonitoringOptions.BookedAlertHours, StuckShipmentDetector.BookedTooLong (Jobs.cs:8) |
| SHP-18 | How many past scans does a customer see on the tracking page? | The latest 25. Older scans are cut off before the timeline is built | OrderTracking/ScanCodes.cs:35 | ScanHistoryPolicy.KeepLast, ScanHistoryPolicy.Trim |
| SHP-19 | How soon is a customer told that a parcel is late in production? | 8 hours after the estimated date (the code default is 12), and only when delay notices are switched on, which production does | OrderTracking/appsettings.Production.json:10 | TrackingOptions.DelayNoticeAfterHours, DelayNoticePlanner.ShouldNotify |
| SHP-20 | How many times can someone mistype the postal code on a tracking page in production? | 4 wrong attempts, then the order is locked for 30 minutes. Only if the setting is 0 or less does the code fall back to 3 attempts and an hour | OrderTracking/appsettings.Production.json:11 | AccessOptions.MaxWrongGuesses, TrackingAccessGuard.Verify (fallback at line 6) |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| SHP-21 | At most how many carrier calls can one label request cause? | 8: `AttemptBudget.Base` 3, `LabelRetry.Attempts` = Base + 1 = 4, times `CarrierPair.Count` 2 | ShipmentApi/Attempts.cs:21 | LabelRequestCeiling.MaxCalls (via LabelRetry.Attempts, CarrierPair.Count, AttemptBudget.Base) |
| SHP-22 | By how many hours is the carrier's estimate pushed back before the customer sees it? | 12 (`EtaPadding.Hours = 24` in LegacyEta.cs is `[Obsolete]` and not used anywhere) | OrderTracking/EtaDisplay.cs:6 | EtaDisplay.PadHours, EtaPresenter.Describe |
| SHP-23 | What does the customs charge come to for a parcel to Great Britain declared at 500.00 EUR? | 3057 cents: band edge 50000 is in the 450 bp band (`<=`), duty 2250, GB uplift 5% = 112 (integer division), plus broker fee 695 | ShipmentApi/CustomsCharges.cs:41 | CustomsCharge.TotalCents (via DutyBands.RateFor, DestinationUplift.Percent, BrokerFee) |
