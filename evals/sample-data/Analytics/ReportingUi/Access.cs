namespace Shop.Analytics.ReportingUi;

public sealed record ReportingUser(string Name, IReadOnlyCollection<string> Roles);

/// <summary>Which roles may open which dashboard. A dashboard without an entry is open to every signed-in user.</summary>
public sealed class DashboardAccessPolicy(IReadOnlyDictionary<string, string[]> rules)
{
    public static DashboardAccessPolicy Default { get; } = new(new Dictionary<string, string[]>
    {
        ["sales-daily"] = ["analyst", "finance", "management"],
        ["catalog-health"] = ["analyst", "catalog"]
    });

    public bool CanOpen(ReportingUser user, string dashboardId) =>
        !rules.TryGetValue(dashboardId, out var allowed) || user.Roles.Any(r => allowed.Contains(r, StringComparer.OrdinalIgnoreCase));

    public void Demand(ReportingUser user, string dashboardId)
    {
        if (!CanOpen(user, dashboardId)) throw new ForbiddenReportException(user.Name, dashboardId);
    }
}

public static class UserClaims
{
    public static ReportingUser FromClaims(IEnumerable<KeyValuePair<string, string>> claims)
    {
        var list = claims.ToList();
        var name = list.FirstOrDefault(c => c.Key == "name").Value ?? "anonymous";
        var roles = list.Where(c => c.Key == "role").Select(c => c.Value).ToArray();
        return new ReportingUser(name, roles);
    }
}
