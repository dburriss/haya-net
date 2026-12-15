namespace Shop.Billing.Contracts;

/// <summary>
/// A layout for an invoice that is still being designed: header blocks, line grouping and footer wording per market. The
/// worker builds invoices without it; the template was meant to replace the fixed layout once finance agreed the wording.
/// </summary>
public class DraftInvoiceTemplate
{
    private readonly Dictionary<string, string> _footers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["NL"] = "Betaling binnen 14 dagen na factuurdatum.",
        ["DE"] = "Zahlbar innerhalb von 14 Tagen nach Rechnungsdatum.",
        ["BE"] = "Betaalbaar binnen 14 dagen na factuurdatum.",
        ["FR"] = "Paiement sous 14 jours a compter de la date de facture."
    };

    private readonly List<TemplateBlock> _blocks = [];

    public DraftInvoiceTemplate(string name, string market)
    {
        Name = name;
        Market = market;
        Groups = LineGrouping.ByProduct;
    }

    public string Name { get; }

    public string Market { get; }

    public LineGrouping Groups { get; private set; }

    public IReadOnlyList<TemplateBlock> Blocks => _blocks;

    public DraftInvoiceTemplate Add(string heading, params string[] lines)
    {
        if (string.IsNullOrWhiteSpace(heading)) throw new ArgumentException("A block needs a heading", nameof(heading));
        _blocks.Add(new TemplateBlock(heading.Trim(), lines.Where(l => l.Length > 0).ToArray()));
        return this;
    }

    public DraftInvoiceTemplate GroupBy(LineGrouping grouping)
    {
        Groups = grouping;
        return this;
    }

    public DraftInvoiceTemplate Clone(string market)
    {
        var copy = new DraftInvoiceTemplate(Name, market).GroupBy(Groups);
        foreach (var block in _blocks) copy.Add(block.Heading, block.Lines.ToArray());
        return copy;
    }

    public bool Validate(out string problem)
    {
        if (_blocks.Count == 0)
        {
            problem = "no blocks";
            return false;
        }

        if (_blocks.Select(b => b.Heading).Distinct(StringComparer.OrdinalIgnoreCase).Count() != _blocks.Count)
        {
            problem = "duplicate heading";
            return false;
        }

        problem = "";
        return true;
    }

    public string Footer() =>
        _footers.TryGetValue(Market, out var text) ? text : "Payment due within 14 days of the invoice date.";

    public IReadOnlyList<string> Render(string number, DateOnly issued, IReadOnlyList<TemplateLine> lines)
    {
        var output = new List<string>
        {
            $"{Name} {number}",
            $"Issued {issued:yyyy-MM-dd}, due {issued.AddDays(14):yyyy-MM-dd}"
        };

        foreach (var block in _blocks)
        {
            output.Add(block.Heading.ToUpperInvariant());
            output.AddRange(block.Lines);
        }

        foreach (var group in Group(lines))
        {
            output.Add(group.Key);
            foreach (var line in group)
                output.Add($"  {line.Quantity} x {line.Description} {Cents(line.UnitCents)}");
            output.Add($"  subtotal {Cents(group.Sum(l => l.Quantity * l.UnitCents))}");
        }

        var total = lines.Sum(l => l.Quantity * l.UnitCents);
        output.Add($"Total {Cents(total)} (VAT {Cents(VatIncluded(total))} included)");
        output.Add(Footer());
        return output;
    }

    public static long VatIncluded(long grossCents) =>
        (long)Math.Round(grossCents * 21m / 121m, MidpointRounding.ToEven);

    private IEnumerable<IGrouping<string, TemplateLine>> Group(IReadOnlyList<TemplateLine> lines) =>
        Groups == LineGrouping.ByProduct
            ? lines.GroupBy(l => l.Description)
            : lines.GroupBy(l => l.Category);

    public IReadOnlyDictionary<string, long> Subtotals(IReadOnlyList<TemplateLine> lines) =>
        Group(lines).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity * l.UnitCents));

    private static string Cents(long cents) => (cents / 100m).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public enum LineGrouping
    {
        ByProduct,
        ByCategory
    }

    public record TemplateBlock(string Heading, IReadOnlyList<string> Lines);

    public record TemplateLine(string Description, string Category, int Quantity, long UnitCents);
}
