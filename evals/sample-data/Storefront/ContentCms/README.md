# ContentCms

Where the content team edits homepage banners and landing pages. The storefront reads published content through the
placement endpoints; nothing is written from the shop side.

## Concepts

- **Placement**: a slot on the site (`home-hero`, `category-top`, `basket-strip`).
- **Banner**: a headline, a target and a schedule. Hidden banners are never served.
- **Landing page**: addressed by slug and locale; every save creates a revision.

## Configuration

`appsettings.json` has the development defaults. Production turns approvals on, so a page has to be reviewed by a second
editor before it can be published. Retention windows for drafts and the audit trail are under `ContentCms:Retention`.

## Database

The schema is owned by the content database project; this app only reads and writes through the repositories in
`Repositories.cs`. The health check fails if the applied migration version is behind what the code expects.
