using System.Text;

namespace Shop.Analytics.ReportingUi;

public sealed record ExportResult(string FileName, string Content, bool Truncated);

/// <summary>Turns a tile's rows into a CSV download.</summary>
public sealed class CsvExporter(ReportingFlags flags)
{
    // Downloads stop here so the browser is not handed a file that spreadsheets cannot open anyway.
    public const int MaxRows = 50_000;

    public ExportResult Export(string title, IReadOnlyList<IDictionary<string, object?>> rows, DateTimeOffset now)
    {
        if (!flags.AllowCsvExport) throw new ExportDisabledException();

        var builder = new StringBuilder();
        var columns = rows.FirstOrDefault()?.Keys.ToList() ?? [];
        builder.AppendLine(string.Join(',', columns.Select(Escape)));

        var written = 0;
        foreach (var row in rows)
        {
            if (written == MaxRows) break;
            builder.AppendLine(string.Join(',', columns.Select(c => Escape(row.TryGetValue(c, out var v) ? v : null))));
            written++;
        }

        var truncated = rows.Count > MaxRows;
        if (truncated) builder.AppendLine($"# truncated at {MaxRows} rows");
        return new ExportResult($"{Slug(title)}-{now:yyyyMMdd}.csv", builder.ToString(), truncated);
    }

    private static string Escape(object? value)
    {
        var text = Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture) ?? "";
        return text.Contains(',') || text.Contains('"') || text.Contains('\n') ? $"\"{text.Replace("\"", "\"\"")}\"" : text;
    }

    private static string Slug(string title) =>
        new string(title.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
}

/// <summary>Earlier PDF export, replaced by the CSV download.</summary>
[Obsolete("PDF reports were retired with the old Metabase theme. Use CsvExporter.")]
public static class LegacyPdfReport
{
    public const string ContentType = "application/pdf";

    public static byte[] Render(string title, IEnumerable<string> lines) =>
        Encoding.UTF8.GetBytes($"%PDF-1.4\n% {title}\n{string.Join('\n', lines)}");
}
