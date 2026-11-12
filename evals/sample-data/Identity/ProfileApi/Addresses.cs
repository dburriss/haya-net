using System.Text.RegularExpressions;
using Npgsql;

namespace Shop.Identity.ProfileApi;

public record AddressEntry(string Id, string UserId, string Label, string Line1, string PostalCode, string City, string Country, bool IsDefault);

/// <summary>Saved delivery addresses of one customer.</summary>
public class AddressBook
{
    // A customer cannot keep more than this many saved addresses.
    public const int Capacity = 8;

    private readonly List<AddressEntry> _entries;

    public AddressBook(IEnumerable<AddressEntry> entries) => _entries = entries.ToList();

    public IReadOnlyList<AddressEntry> Entries => _entries;

    public AddressEntry Add(AddressEntry entry)
    {
        if (_entries.Count >= Capacity) throw new AddressLimitException(Capacity);

        var made = _entries.Count == 0 ? entry with { IsDefault = true } : entry;
        if (made.IsDefault)
        {
            for (var i = 0; i < _entries.Count; i++) _entries[i] = _entries[i] with { IsDefault = false };
        }
        _entries.Add(made);
        return made;
    }

    public bool Remove(string id)
    {
        var removed = _entries.RemoveAll(e => e.Id == id) > 0;
        if (removed && _entries.Count > 0 && !_entries.Any(e => e.IsDefault))
            _entries[0] = _entries[0] with { IsDefault = true };
        return removed;
    }
}

public static class PostalCodeRules
{
    private static readonly Dictionary<string, Regex> Patterns = new()
    {
        ["NL"] = new Regex(@"^\d{4}\s?[A-Z]{2}$", RegexOptions.Compiled),
        ["DE"] = new Regex(@"^\d{5}$", RegexOptions.Compiled),
        ["BE"] = new Regex(@"^\d{4}$", RegexOptions.Compiled),
        ["GB"] = new Regex(@"^[A-Z]{1,2}\d[A-Z\d]? ?\d[A-Z]{2}$", RegexOptions.Compiled),
    };

    public static bool IsValid(string country, string postalCode) =>
        Patterns.TryGetValue(country.ToUpperInvariant(), out var pattern)
            ? pattern.IsMatch(postalCode.Trim().ToUpperInvariant())
            : postalCode.Trim().Length is >= 3 and <= 10;
}

public class AddressRepository(NpgsqlDataSource dataSource)
{
    private const string ForUser = "select id, user_id, label, line1, postal_code, city, country, is_default from addresses where user_id = @user order by is_default desc, label";
    private const string Upsert = """
        insert into addresses (id, user_id, label, line1, postal_code, city, country, is_default)
        values (@id, @user, @label, @line1, @postal, @city, @country, @default)
        on conflict (id) do update set label = @label, line1 = @line1, postal_code = @postal, city = @city, country = @country, is_default = @default
        """;
    private const string Delete = "delete from addresses where id = @id and user_id = @user";

    public async Task<AddressBook> Load(string userId)
    {
        var cmd = dataSource.CreateCommand(ForUser);
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        await using var reader = await cmd.ExecuteReaderAsync();
        var rows = new List<AddressEntry>();
        while (await reader.ReadAsync())
        {
            rows.Add(new AddressEntry(
                reader.GetFieldValue<string>(0), reader.GetFieldValue<string>(1), reader.GetFieldValue<string>(2),
                reader.GetFieldValue<string>(3), reader.GetFieldValue<string>(4), reader.GetFieldValue<string>(5),
                reader.GetFieldValue<string>(6), reader.GetFieldValue<bool>(7)));
        }
        return new AddressBook(rows);
    }

    public async Task Save(AddressEntry entry)
    {
        var cmd = dataSource.CreateCommand(Upsert);
        cmd.Parameters.Add(new NpgsqlParameter("id", entry.Id));
        cmd.Parameters.Add(new NpgsqlParameter("user", entry.UserId));
        cmd.Parameters.Add(new NpgsqlParameter("label", entry.Label));
        cmd.Parameters.Add(new NpgsqlParameter("line1", entry.Line1));
        cmd.Parameters.Add(new NpgsqlParameter("postal", entry.PostalCode));
        cmd.Parameters.Add(new NpgsqlParameter("city", entry.City));
        cmd.Parameters.Add(new NpgsqlParameter("country", entry.Country));
        cmd.Parameters.Add(new NpgsqlParameter("default", entry.IsDefault));
        await cmd.ExecuteNonQueryAsync();
    }

    public async Task<bool> Remove(string userId, string id)
    {
        var cmd = dataSource.CreateCommand(Delete);
        cmd.Parameters.Add(new NpgsqlParameter("id", id));
        cmd.Parameters.Add(new NpgsqlParameter("user", userId));
        return await cmd.ExecuteNonQueryAsync() > 0;
    }
}
