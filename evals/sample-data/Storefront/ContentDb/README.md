# ContentDb

PostgreSQL schema for the editorial content: banners, landing pages, revisions, media metadata and the audit trail.

Migrations are numbered and applied in order. `ExtraMigrations.cs` holds everything after the first three; the runner in
`Migrations.cs` refuses a gap in the sequence. `Maintenance.cs` lists the housekeeping statements the DBA schedules.

Never edit an applied migration; add a new one.
