# FraudModel

Serves the fraud probability model over gRPC. Callers send a map of numeric features and get a probability back.

## Versions

Fitted weights are kept per version in `WeightSets`; `v4` is the one served (`Weights.Current`). A shadow version can be
run next to it in development, see `Model:ShadowVersion`.

## Operations

- A fresh instance reports ready only after `WarmupPredictions` predictions.
- Every Nth prediction is logged to `prediction_log` for the drift report.
- Newly fitted weights are published to the bucket in `Storage:WeightsBucket` and picked up by `WeightsReloadJob`.
