# Warehouse facts

Planted facts for the code-question eval. File paths are relative to `evals/sample-data/Warehouse/`.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| WHS-01 | How long can a stock hold last at most? | 60 minutes. A longer request is clamped to 60, and a request of 0 or less gets the 10 minute default | StockReservation/Domain.cs:6 | ReservationRules.MaxHoldMinutes (applied in ReservationRules.HoldFor, line 8) |
| WHS-02 | What is held when one product in an order is out of stock? | Nothing. The reply is `Reserved = false` with every short SKU listed, and no line is held, so the order is all-or-nothing | StockReservation/StockReservation.cs:33 | StockReservation.Reserve |
| WHS-03 | What happens when the same order's reserve request arrives twice? | The order's earlier holds are released before the lines are held again, so quantities are never counted twice | StockReservation/StockReservation.cs:36 | StockReservation.Reserve, StockDbClient.ReleaseOrder |
| WHS-04 | When is a product flagged as running low? | Fewer than 5 available units. 5 or more is in stock; 0 or less is out of stock | StockLevels/Domain.cs:12 | StockLevelPolicy.LowStockThreshold, StockLevelPolicy.StatusFor (line 15) |
| WHS-05 | How old can a stock figure be when the catalog gets it? | Up to 30 seconds. A cached count is reused only while it is younger than MaxAge | StockLevels/Domain.cs:23 | StockLevelCache.MaxAge, StockLevelCache.TryGet |
| WHS-06 | How many products can a catalog request ask about at once? | 100 SKUs. More than that is refused with an ArgumentException | StockLevels/Validation.cs:8 | StockLevelPolicy.MaxSkusPerRequest, StockLevelsValidator.Validate |
| WHS-07 | How many units can be left unpicked on a line before the picker needs a stock review? | More than 2 missing units holds the line for review. Up to 2 units can be closed short by the picker | PickingApp/Domain.cs:34 | PickRules.MaxShortUnits, PickRules.CheckShort (line 48) |
| WHS-08 | How often is a shipment confirmation retried when the shipment service is busy? | 3 retries (4 attempts) on HTTP 503 or 429, waiting 250 ms times the attempt number before each retry | PickingApp/PickingApp.cs:100 | ShipmentApiClient.MaxRetries, ShipmentApiClient.ConfirmPicked |
| WHS-09 | What does a picker see when the stock service is slow or down? | After a 2 second patience window, or on an HTTP error, every line shows unknown stock (`Available` is null). Picking carries on | PickingApp/PickingApp.cs:68 | StockLevelsClient.Patience, StockLevelsClient.Find (catch at line 80) |
| WHS-10 | What stops the database from holding more units than it has? | Check constraint `reserved_within_on_hand` (`reserved <= on_hand`), added in migration 3 | StockDb/StockDb.cs:41 | StockDb.Migrations |
| WHS-11 | How many products does StockLevels read from the database per query in production? | 200 per batch. The code default is 40 and the shared appsettings.json says 50, but the production file overrides it | StockLevels/appsettings.Production.json:12 | StockLevelsOptions.ReadBatchSize (StockLevels:ReadBatchSize) |
| WHS-12 | How long may a stock query take in production before it is abandoned? | 8 seconds. Production overrides the 15 second default of both the code and appsettings.json | StockLevels/appsettings.Production.json:14 | DatabaseOptions.CommandTimeoutSeconds (StockLevels:Database:CommandTimeoutSeconds) |
| WHS-13 | Which products never show up in an availability report? | Sample and test stock: any SKU starting with `SMP-` (case-insensitive) is filtered out | StockLevels/Extensions.cs:15 | StockLevelsExtensions.IsSellableSku, SkuConventions.SamplePrefix (line 30) |
| WHS-14 | How long after a hold runs out is the stock actually given back in production? | 5 minutes (300 seconds). The sweeper only treats a hold as stale once expiry plus the grace period has passed. The code falls back to 2 minutes only when the setting is 0 or less | StockReservation/appsettings.Production.json:10 | SweeperOptions.GraceSeconds, HoldSweeper.FindStale |
| WHS-15 | How many units of one product may a single hold ask for? | 99. A line above that is refused as `QuantityTooLarge` before any stock is touched | StockReservation/Handlers.cs:11 | ReservationOptions.MaxUnitsPerLine, ReservationRequestChecker.Check |
| WHS-16 | By how much can a payment page prolong a hold in one go? | At most 30 minutes per call. Asking for more is clamped, and 0 or less becomes 1 minute | StockReservation/Handlers.cs:26 | ExtendHoldHandler.MaxExtension (line 19), ExtendHoldHandler.Handle |
| WHS-17 | In what order does a picker walk the aisles? | Aisles ascend, but even-numbered aisles are walked from the far bay back (a snake), unless `Route:Snake` is off | PickingApp/Location.cs:35 | WalkRoute.Order |
| WHS-18 | After how long does an untouched pick list close on the floor in production? | 25 minutes without a scan. The code default is 20 and the shared appsettings.json says 30 | PickingApp/appsettings.Production.json:9 | SessionOptions.IdleTimeoutMinutes, PickSessionStore.Idle |
| WHS-19 | How does the scanner tell a tote label from a product barcode? | A code starting with `99` is a tote or cage label; it is never read as a product | PickingApp/Barcodes.cs:13 | BarcodeFormats.TotePrefix, BarcodeFormats.Classify |

## Hard-tier facts

Added for the code-level medium and hard tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). Several are traps: same-named types in two apps, a production override, dead code, a stale README. Paths are relative to this system's folder.

| id | question | answer | file:line | class.member |
| --- | --- | --- | --- | --- |
| WHS-20 | How many days does the reservation service keep its audit trail? | 365 (PickingApp has a same-named `AuditTrailRetention` of 30) | StockReservation/AuditTrail.cs:6 | AuditTrailRetention.KeepDays |
| WHS-21 | How many days does the picking app keep scan history? | 30 (decoy for WHS-20) | PickingApp/AuditTrail.cs:6 | AuditTrailRetention.KeepDays |
| WHS-22 | How many tasks does one page of the picker's worklist show? | 24 (label sheets show 40; ReportingUi pages hold 100) | PickingApp/Worklist.cs:6 | WorklistPaging.PageSize |
| WHS-23 | How long is the allocation plan memo reused in the reservation service? | 5 minutes | StockReservation/ReservationMemo.cs:6 | ReservationMemo.Ttl |
| WHS-24 | How long is the availability memo reused in StockLevels? | 45 seconds | StockLevels/AvailabilityMemo.cs:6 | AvailabilityMemo.Ttl |
| WHS-25 | How long is the task list memo reused in the picking app? | 10 minutes (PickingApp does not read StockDb directly) | PickingApp/TaskMemo.cs:6 | TaskMemo.Ttl |
| WHS-26 | Below how many available units is an item reported as low stock? | 5. The README says 10, but the code wins | StockLevels/Domain.cs:12 (README.md:28 is stale) | StockLevelPolicy.LowStockThreshold |
| WHS-27 | How many units does the reorder calculation propose for 180 sold in the window, 40 on hand, 60 on order, overseas supplier, packs of 24? | 168: per-day demand 180/28 = 6 (integer division), cover 6 x 35 days x 120% = 252, need 152, rounded up to 168, above the minimum order of 100 | StockLevels/ReorderPlan.cs:40 | ReorderQuantity.For (via DemandWindow.Days, SupplierLead.Days, SafetyBuffer.Percent, PackRounding.RoundUp, MinimumOrder.Units) |
