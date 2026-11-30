# Planted facts: index

Each system folder has a `FACTS.md`: facts the code answers that a coding agent is asked about in the eval. Each row
gives the question, the answer, the file and line, and the class and member that hold it. The facts themselves are not
copied here, so they are only in one place.

| System | Facts | Ids | File |
| --- | --- | --- | --- |
| Analytics | 6 | `ANL-01` to `ANL-06` | [Analytics/FACTS.md](Analytics/FACTS.md) |
| Billing | 19 | `BIL-01` to `BIL-19` | [Billing/FACTS.md](Billing/FACTS.md) |
| Catalog | 30 | `CAT-01` to `CAT-30` | [Catalog/FACTS.md](Catalog/FACTS.md) |
| Identity | 6 | `IDN-01` to `IDN-06` | [Identity/FACTS.md](Identity/FACTS.md) |
| Notifications | 6 | `NTF-01` to `NTF-06` | [Notifications/FACTS.md](Notifications/FACTS.md) |
| Ordering | 19 | `ORD-01` to `ORD-19` | [Ordering/FACTS.md](Ordering/FACTS.md) |
| Shipping | 10 | `SHP-01` to `SHP-10` | [Shipping/FACTS.md](Shipping/FACTS.md) |
| Storefront | 8 | `STF-01` to `STF-08` | [Storefront/FACTS.md](Storefront/FACTS.md) |
| Warehouse | 10 | `WHS-01` to `WHS-10` | [Warehouse/FACTS.md](Warehouse/FACTS.md) |
| **Total** | **114** | | |

## Ids

An id is a three-letter prefix for the system and a two-digit number: `ORD-08` is the eighth fact in Ordering. The
prefix is the system's own, so an id is unique across the sample data. The number is the row order in the system's
file, not a ranking.

Paths in a system's `FACTS.md` are relative to that system's folder (`Ordering/OrderService/Pricing.cs` is
`evals/sample-data/Ordering/OrderService/Pricing.cs`). Line numbers are taken after the code was final, so a change to a
sample file means its `FACTS.md` line numbers need checking again.

## Hard-tier facts

Each system's `FACTS.md` ends with a "Hard-tier facts" section for the code-level tasks (`tasks-code-medium.yaml`, `tasks-code-hard.yaml`). The tables above predate several rows already in the system files; this section only adds the new ones.

| System | Added | Ids |
| --- | --- | --- |
| Billing | 13 | `BIL-45` to `BIL-57` |
| Catalog | 6 | `CAT-63` to `CAT-68` |
| Identity | 3 | `IDN-16` to `IDN-18` |
| Notifications | 3 | `NTF-14` to `NTF-16` |
| Ordering | 4 | `ORD-47` to `ORD-50` |
| Shipping | 3 | `SHP-21` to `SHP-23` |
| Storefront | 3 | `STF-18` to `STF-20` |
| Warehouse | 8 | `WHS-20` to `WHS-27` |
| Analytics | 2 | `ANL-16` to `ANL-17` |
| **Added** | **45** | |
