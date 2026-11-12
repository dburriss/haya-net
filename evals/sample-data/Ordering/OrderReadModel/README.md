# OrderReadModel

A worker that consumes the order events topic and keeps a denormalised, query friendly copy of every order in a
separate Postgres database. The account pages and the support tool read from it so they never touch the write side.

## How it behaves

- One event at a time: parse, project, then commit. The commit is last on purpose.
- Event types it does not recognise are skipped; the topic gains new types now and then.
- Rows are keyed by order id and carry the offset of the event that last changed them.
- An event that fails repeatedly is parked and reported on the admin endpoint.

## Configuration

`Projector` section of `appsettings.json`. The consumer group differs per environment because the production group was
reset once after a schema change; do not copy the dev value.

## Local development

```
dotnet run --project OrderReadModel
```
