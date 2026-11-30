namespace Shop.Identity.UserDb;

/// <summary>Tables added after the first three migrations. They are applied after UserDb.Migrations, in version order.</summary>
public static class LaterMigrations
{
    public static IReadOnlyList<Migration> All { get; } = new[]
    {
        new Migration(4, "create login audit", """
            create table login_audit (
              user_id uuid not null references users(id),
              device text not null,
              country char(2) not null,
              ip_address text not null,
              at timestamptz not null,
              succeeded boolean not null
            );
            create index ix_login_audit_user_at on login_audit (user_id, at desc);
            """),
        new Migration(5, "create password history", """
            create table password_history (
              user_id uuid not null references users(id),
              password_hash text not null,
              changed_at timestamptz not null
            );
            create index ix_password_history_user on password_history (user_id, changed_at desc);
            """),
        new Migration(6, "create addresses", """
            create table addresses (
              id uuid primary key,
              user_id uuid not null references users(id),
              label text not null,
              line1 text not null,
              postal_code text not null,
              city text not null,
              country char(2) not null,
              is_default boolean not null default false
            );
            create index ix_addresses_user on addresses (user_id);
            """),
        new Migration(7, "create closure requests", """
            create table closure_requests (
              user_id uuid primary key references users(id),
              requested_at timestamptz not null,
              erase_after timestamptz not null
            );
            create table reset_tokens (
              token_hash text primary key,
              user_id uuid not null references users(id),
              expires_at timestamptz not null,
              consumed boolean not null default false
            );
            """),
    };
}
