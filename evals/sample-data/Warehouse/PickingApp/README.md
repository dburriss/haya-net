# PickingApp

The web app that runs on the handheld scanners on the warehouse floor. A picker opens an order, scans what goes into
the tote, and the order is handed over to shipping when the last line is closed.

## Where things are

| File | What |
| --- | --- |
| `PickingApp.cs` | The picking flow and the two services it calls |
| `Domain.cs` | Pick list and the rules for scans and shorts |
| `Location.cs` | Bin locations and the walking route |
| `Sessions.cs` | One open pick list per order, with an idle timeout |
| `Scanning.cs`, `Barcodes.cs` | Scanner input |

## Configuration

Everything under `Picking` in `appsettings.json`. Production is stricter: fewer open lists per picker, tote scan
required, and a shorter idle timeout. Floor supervisors ask for changes in #warehouse-floor.

## Known quirks

- Tote labels start with `99`; they are never treated as product codes.
- Aisles are walked in a snake: up one, down the next.
- The old A1..Z9 shelf codes still appear in a few zones, see `LegacyBayCodes`.
