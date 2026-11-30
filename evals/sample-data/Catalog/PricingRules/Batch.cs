using System.Globalization;

namespace Shop.Catalog.PricingRules;

public record BatchOutcome(int Accepted, IReadOnlyList<string> Errors);

public class BatchLoader(RuleLimitsOptions limits)
{
    public BatchOutcome Parse(string csv, out IReadOnlyList<Rule> rules)
    {
        var parsed = new List<Rule>();
        var errors = new List<string>();
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length - 1 > limits.MaxRulesPerBatch)
        {
            rules = parsed;
            return new BatchOutcome(0, new[] { $"At most {limits.MaxRulesPerBatch} rules per upload" });
        }

        foreach (var (line, number) in lines.Skip(1).Select((l, i) => (l, i + 2)))
        {
            var cells = line.Split(';');
            if (cells.Length != 5 || !long.TryParse(cells[2], out var value)
                || !DateTimeOffset.TryParse(cells[3], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var from)
                || !DateTimeOffset.TryParse(cells[4], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var until)
                || !Enum.TryParse<RuleKind>(cells[1], true, out var kind))
            {
                errors.Add($"line {number}: cannot read");
                continue;
            }
            parsed.Add(new Rule(cells[0].Trim(), kind, value, from, until));
        }

        rules = parsed;
        return new BatchOutcome(parsed.Count, errors);
    }
}
