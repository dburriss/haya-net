# EventCollector

Worker that moves business events from Kafka into the analytics warehouse.

## What it does

Every cycle it reads a batch from each topic, parses and checks the messages, inserts the good rows in one write and
parks the rest. Offsets are committed after the insert.

## Running locally

```
dotnet run --project EventCollector.csproj
```

Settings come from `appsettings.json`, overlaid by `appsettings.<Environment>.json`. The environment is taken from
`DOTNET_ENVIRONMENT`.

## Operations

- Metrics are published on the `shop.analytics.collector` meter.
- The `/status` document reports the health probes; the pod is restarted when it turns unhealthy.
- Replaying a topic: reset the consumer group offsets, the deduplication window covers short replays.
