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
