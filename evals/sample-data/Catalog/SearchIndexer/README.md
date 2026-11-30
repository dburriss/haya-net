# SearchIndexer

Worker that keeps the Elasticsearch products index in step with the catalog. It reads the product changes topic and
writes one document per product.

## Flow

1. Poll the topic (one message at a time through the consumer client).
2. Read the message: a message with a key and no value is a removal.
3. Validate, then write or delete the document.
4. Commit the offset.

## Reindexing

To change the mapping, create the next index version with `IndexSettings.Mapping`, run `ReindexJob` against a snapshot,
and switch the `products` alias by hand once the counts match.

## Poison messages

A message that fails repeatedly is parked in memory and reported, so one bad product does not stop its partition. The
number of attempts is configured per environment.
