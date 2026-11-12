using System.Security.Cryptography;
using System.Text;

namespace Shop.Catalog.PricingRules;

public static class RulesEtag
{
    public static string For(IReadOnlyList<Rule> rules)
    {
        var text = string.Join('|', rules.Select(r => $"{r.Sku}:{r.Kind}:{r.Value}:{r.ValidFrom:O}:{r.ValidUntil:O}"));
        var hash = SHA1.HashData(Encoding.UTF8.GetBytes(text));
        return $"\"{Convert.ToHexString(hash)[..16].ToLowerInvariant()}\"";
    }

    public static bool Matches(string? ifNoneMatch, string current) => ifNoneMatch == current;
}
