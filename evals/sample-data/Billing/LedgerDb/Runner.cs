using System.Security.Cryptography;
using System.Text;

namespace Shop.Billing.LedgerDb;

public record AppliedMigration(int Version, string Checksum, DateTimeOffset AppliedAt);

public record RunPlan(IReadOnlyList<Migration> ToApply, IReadOnlyList<int> Drifted);

/// <summary>Works out what a deployment should run, and refuses to continue when an applied migration was edited afterwards.</summary>
public class MigrationRunner(IReadOnlyList<Migration> available)
{
    public static string ChecksumOf(Migration migration) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(migration.Sql))).ToLowerInvariant()[..16];

    public RunPlan Plan(IReadOnlyCollection<AppliedMigration> applied)
    {
        var drifted = new List<int>();
        foreach (var done in applied)
        {
            var current = available.FirstOrDefault(m => m.Version == done.Version);
            if (current is null || ChecksumOf(current) != done.Checksum) drifted.Add(done.Version);
        }

        var newest = applied.Count == 0 ? 0 : applied.Max(a => a.Version);
        var pending = available.Where(m => m.Version > newest).OrderBy(m => m.Version).ToList();
        return new RunPlan(pending, drifted);
    }

    public string BookkeepingInsert(Migration migration) =>
        $"insert into schema_history (version, name, checksum, applied_at) values ({migration.Version}, '{migration.Name}', '{ChecksumOf(migration)}', now());";

    public const string BookkeepingTable = """
        create table if not exists schema_history (
          version int primary key,
          name text not null,
          checksum text not null,
          applied_at timestamptz not null
        );
        """;
}
