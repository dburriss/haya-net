# AuthApi

Sign-in service for the web shop. Checks credentials, issues short-lived access tokens and rotating refresh tokens, and
handles password changes and resets.

## Running locally

```
dotnet run --project AuthApi
```

It needs a Postgres database called `users` (see the `UserDb` repo for the schema). Connection details are in
`appsettings.json`; production overrides live in `appsettings.Production.json`.

## Layout

- `AuthApi.cs` entry class and the database client
- `Domain.cs`, `Validation.cs` tokens, password hashing, lockout, password rules
- `Reset.cs` password reset links
- `Risk.cs` sign-in risk scoring and the step-up decision
- `Persistence.cs` audit, history and reset-token queries
- `Jobs.cs` background clean-up
- `Telemetry.cs` metrics and health probes

## Configuration

Options are read from the `Auth` section. An environment file replaces whole sections of the base file, so repeat any
value you still need.

## On call

If sign-ins fail across the board check the `signing-key` health probe first: keys are rotated every 90 days.
