# FraudCheck

Scores a basket for fraud risk during checkout. The checkout flow posts the basket id and amount; we turn the order into
features, ask the model for a probability and return a score between 0 and 1.

## What the score means

| Score | Decision |
| --- | --- |
| below `Fraud:ReviewFrom` | allow |
| from `ReviewFrom` | hold for review |
| from `DeclineFrom` | decline |

The thresholds are in configuration and differ per environment, see `appsettings.json` and `appsettings.Production.json`.

## Notes

- Scores are cached per basket for a short time (`ScoreCacheSeconds`).
- `ModelBreaker` stops calls to the model after repeated failures; checkout carries on with a neutral score.
- Decisions are stored in `fraud_decisions` for the review queue.
