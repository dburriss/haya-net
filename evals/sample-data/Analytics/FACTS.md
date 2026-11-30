# Analytics facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Analytics/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| ANL-01 | How many events are pulled from one topic in a single cycle? | At most 500 messages per topic per cycle, and the whole cycle is one warehouse insert. A read also stops early when a topic has nothing new for two seconds | EventCollector/EventCollector.cs:22 (ChunkSize), :56 (insert), :85 (ReadBatch) | EventCollector.ChunkSize, EventCollector.CollectOnce, OrderEventsClient.ReadBatch |
| ANL-02 | What happens to an event the collector cannot read, or to an order event whose type it does not know? | Neither is dropped. Each one is written to the `dead_letters` table with its topic, offset and payload, and the cycle carries on. Unknown order types are refused by the parser | EventCollector/EventCollector.cs:35 (order), :49 (catalogue); EventCollector/Domain.cs:19 (known types), :36 (JSON error) | EventCollector.CollectOnce, DataWarehouseClient.Park, EventParser.ParseOrderEvent |
| ANL-03 | When is a Kafka offset committed, and what does a crash in the middle of a cycle cause? | Only after the cycle's rows are inserted: the last message of each topic is committed at the end. A crash before that replays the batch (at-least-once) and never skips rows | EventCollector/EventCollector.cs:56 (insert), :61 and :63 (commit); :99 (OrderEventsClient.Commit) | EventCollector.CollectOnce, OrderEventsClient.Commit |
| ANL-04 | How long does the warehouse keep raw events before they are removed? | 400 days: each daily partition expires after that. Dead letters are kept for 90 days | DataWarehouse/Schema.cs:15 (events), :46 (dead letters) | EventsTable.PartitionExpiryDays, DeadLettersTable.Definition |
| ANL-05 | How stale can a dashboard number be? | Up to 15 minutes. A rendered dashboard is reused from a cache until it is 15 minutes old | ReportingUi/ReportingUi.cs:21 (cache); ReportingUi/Dashboards.cs:42 (Get) | ReportingUi._cache, DashboardCache.Get |
| ANL-06 | How long can a dashboard tile's query run before the page gives up on it? | 30 seconds. The query is cancelled, the tile shows "Data delayed" with no rows, and the rest of the page still renders | ReportingUi/ReportingUi.cs:60 (budget), :65 (CancelAfter); ReportingUi/Dashboards.cs:11 (status) | DataWarehouseClient.RunTile, TileResult.From |
| ANL-07 | How big can one event be before it is turned away? | A quarter of a megabyte: a payload over 262,144 bytes is rejected with the reason `PayloadTooLarge` | EventCollector/Validation.cs:25 | EventValidator.MaxPayloadBytes (checked in EventValidator.Check, order overload) |
| ANL-08 | How far ahead of the clock can an event's timestamp be before it counts as wrong? | Five minutes. Later than that is rejected as `TimestampInFuture` | EventCollector/Validation.cs:28 | EventValidator.FutureTolerance (applied in EventValidator.CheckTime) |
| ANL-09 | How long does the collector wait between attempts when a call keeps failing? | The wait doubles from a base delay (200 ms in code, 250 ms in appsettings.json) up to a ceiling of 30 s in code (20 s in appsettings.json); up to 5 attempts in code (4 in appsettings.json) | EventCollector/Resilience.cs:40 (delay); EventCollector/appsettings.json:8-12 (override) | RetryPolicy.DelayFor, RetryOptions |
| ANL-10 | How often does the collector look for new events in production when it is idle? | Every 45 seconds. The code default is 30 and the base appsettings.json says 20, but the production file overrides it | EventCollector/appsettings.Production.json:3 | Collector:PollIntervalSeconds (CollectorOptions.PollIntervalSeconds, Options.cs:11) |
| ANL-11 | Which personal fields are blanked out of stored events? | `email`, `phone` and `iban`, set in configuration; the code default only masks `email`. The value is replaced by `***` | EventCollector/appsettings.json:6 | Collector:RedactFields (CollectorOptions.RedactFields, Options.cs:18; PayloadRedactor.Mask) |
| ANL-12 | How far back can a user pick when filtering a report? | At most 366 days in one selection; a longer span is refused with a message asking for fewer days | ReportingUi/Filters.cs:14 | DateRangeValidator.MaxSpanDays (checked in DateRangeValidator.EnsureValid) |
| ANL-13 | How many rows does a CSV download contain at most? | 50,000 data rows; the file then ends with a "# truncated" line. appsettings.json carries a smaller ExportRowLimit that the exporter does not read | ReportingUi/Export.cs:11 | CsvExporter.MaxRows (applied in CsvExporter.Export) |
| ANL-14 | What stops a dashboard query without a row cap from returning a whole table? | A `LIMIT 1000` is appended to any statement that does not end in its own LIMIT | ReportingUi/SqlGuard.cs:9 | SqlGuard.DefaultRowLimit (applied in SqlGuard.Prepare) |
| ANL-15 | At what time of day are the e-mailed summaries sent in production? | From 06:00 UTC. The code default is 7 and the base appsettings.json says 8 | ReportingUi/appsettings.Production.json:4 | Reporting:DigestHourUtc (ReportingOptions.DigestHourUtc, Options.cs:14; DigestSchedule.IsDue) |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| ANL-16 | How many rows does one page of a report hold? | 100 | ReportingUi/ReportPaging.cs:6 | ReportPaging.PageSize |
| ANL-17 | How many distinct event names does the conversion dashboard count in the checkout funnel? | 10: cart, checkout and the `_view` browse names, compared without case, minus the four excluded names | EventCollector/FunnelEvents.cs:21 | CheckoutFunnel.Counted (via FunnelSets) |
