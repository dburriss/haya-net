using Haya;

[assembly: App(
    Name = "UserDb",
    Description = "Store for customer accounts",
    System = "Identity",
    Repository = "shop/userdb",
    Owner = "Identity team",
    Technology = "PostgreSQL",
    Kind = AppKind.Database,
    Lifecycle = "production",
    Tier = "1",
    Tags = new[] { "pii", "gdpr", "storage" })]

namespace Shop.Identity.UserDb;

/// <summary>Schema of the accounts database: users, their profiles and the refresh tokens issued to them.</summary>
[Responsibility(Description = "Stores accounts")]
public class UserDb
{
    public static IReadOnlyList<Migration> Migrations { get; } = new[]
    {
        new Migration(1, "create users", """
            create table users (
              id uuid primary key,
              email text not null,
              password_hash text not null,
              created_at timestamptz not null default now(),
              deleted_at timestamptz
            );
            create unique index ux_users_email on users (lower(email)) where deleted_at is null;
            """),
        new Migration(2, "create profiles", """
            create table profiles (
              user_id uuid primary key references users(id),
              display_name text not null,
              locale char(5) not null,
              marketing_opt_in boolean not null default false,
              version int not null default 1
            );
            """),
        new Migration(3, "create refresh tokens", """
            create table refresh_tokens (
              token_hash text primary key,
              family_id text not null,
              user_id uuid not null references users(id),
              expires_at timestamptz not null,
              used boolean not null default false
            );
            create index ix_refresh_family on refresh_tokens (family_id);
            """)
    };

    public static int CurrentVersion => Migrations.Max(m => m.Version);
}
