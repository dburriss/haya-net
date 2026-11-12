# CatalogEvents

The Kafka topic that announces product changes. Producers write one message per changed product; consumers keep their
own copies (the search index, the warehouse catalogue, the analytics dimension) up to date.

## Contract

- Key: the sku.
- Value: JSON as in `Schema.cs`, or nothing when the product was removed.
- The topic is compacted, so a new consumer reading from the start sees the latest state of every product.

A dead-letter topic exists for messages that consumers cannot process.
