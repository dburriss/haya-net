# ProfileApi

Customer profile service: display name, locale, marketing preference, saved delivery addresses, avatar pictures and
account closure requests.

## Running locally

```
dotnet run --project ProfileApi
```

Reads and writes the `users` database. Settings are under the `Profile` key in `appsettings.json`.

## Notes

- Profile writes carry the version the client last saw; stale writes come back as 409.
- Reads in production go to the replica, so a freshly saved profile can lag by a moment. The in-process cache is kept
  short for that reason.
- The CSV export is legacy and only kept until finance has moved over.
