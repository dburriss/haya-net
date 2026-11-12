namespace Shop.Identity.UserDb;

public record RoleGrant(string Role, string Table, string Privileges);

/// <summary>Which service role may touch which table. Applied by the provisioning pipeline, not by the services.</summary>
public static class UserDbRoles
{
    public static IReadOnlyList<RoleGrant> Grants { get; } = new[]
    {
        new RoleGrant("auth_api", "users", "select, update"),
        new RoleGrant("auth_api", "refresh_tokens", "select, insert, update, delete"),
        new RoleGrant("auth_api", "login_audit", "select, insert, delete"),
        new RoleGrant("auth_api", "password_history", "select, insert"),
        new RoleGrant("auth_api", "reset_tokens", "select, insert, update"),
        new RoleGrant("profile_api", "profiles", "select, update"),
        new RoleGrant("profile_api", "addresses", "select, insert, update, delete"),
        new RoleGrant("profile_api", "closure_requests", "select, insert, delete"),
        new RoleGrant("reporting", "users", "select"),
    };

    public static IEnumerable<string> Statements() =>
        Grants.Select(g => $"grant {g.Privileges} on {g.Table} to {g.Role};");
}

public static class SeedData
{
    public static IReadOnlyList<string> LocalDevelopment { get; } = new[]
    {
        "insert into users (id, email, password_hash) values ('00000000-0000-0000-0000-000000000001', 'dev@shop.example', '')",
        "insert into profiles (user_id, display_name, locale) values ('00000000-0000-0000-0000-000000000001', 'Dev Account', 'en-GB')",
    };
}
