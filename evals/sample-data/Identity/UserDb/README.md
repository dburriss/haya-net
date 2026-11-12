# UserDb

PostgreSQL schema for customer accounts: users, profiles, refresh and reset tokens, sign-in audit, password history,
saved addresses and account closure requests.

## Changing the schema

Add a migration to `MoreMigrations.cs` with the next version number. Versions must be contiguous; the schema check in
CI fails otherwise. Never edit a migration that has shipped.

## Retention

Statements for purging old tokens and erasing accounts are in `Maintenance.cs`. The sign-in audit is cut off by the
application, not by the database.

## Access

Each service connects with its own role. `Roles.cs` lists the grants the provisioning pipeline applies.
