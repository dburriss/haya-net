using System.Text.RegularExpressions;

namespace Shop.Storefront.WebShop;

public record ValidationFailure(string Field, string Message);

public record ValidationOutcome(IReadOnlyList<ValidationFailure> Failures)
{
    public bool IsValid => Failures.Count == 0;

    public static ValidationOutcome Ok { get; } = new(Array.Empty<ValidationFailure>());

    public static ValidationOutcome Fail(string field, string message) => new(new[] { new ValidationFailure(field, message) });
}

public class BasketLineValidator
{
    // A single basket line is capped so one mistyped quantity cannot reserve the whole warehouse stock.
    public const int MaxQuantityPerLine = 10;
    private static readonly Regex SkuShape = new("^[A-Z]{2}-[0-9]{6}$", RegexOptions.Compiled);

    public ValidationOutcome Validate(BasketAddRequest request)
    {
        var failures = new List<ValidationFailure>();
        if (!SkuShape.IsMatch(request.Sku)) failures.Add(new("sku", "Unknown article number format"));
        if (request.Quantity < 1) failures.Add(new("quantity", "Quantity must be at least one"));
        if (request.Quantity > MaxQuantityPerLine) failures.Add(new("quantity", $"At most {MaxQuantityPerLine} per line"));
        return new ValidationOutcome(failures);
    }
}

public class PostcodeValidator
{
    private static readonly Regex Dutch = new(@"^[1-9][0-9]{3}\s?[A-Z]{2}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Belgian = new(@"^[1-9][0-9]{3}$", RegexOptions.Compiled);

    public ValidationOutcome Validate(string country, string postcode)
    {
        var ok = country.ToUpperInvariant() switch
        {
            "NL" => Dutch.IsMatch(postcode.Trim()),
            "BE" => Belgian.IsMatch(postcode.Trim()),
            _ => postcode.Trim().Length is >= 3 and <= 10
        };
        return ok ? ValidationOutcome.Ok : ValidationOutcome.Fail("postcode", "That postcode does not look right");
    }
}

public class PaymentTokenValidator
{
    private const string Prefix = "pm_";
    private const int ExactLength = 27;

    public ValidationOutcome Validate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return ValidationOutcome.Fail("paymentToken", "Choose a payment method");
        if (!token.StartsWith(Prefix, StringComparison.Ordinal) || token.Length != ExactLength)
            return ValidationOutcome.Fail("paymentToken", "Payment method was not recognised");
        return ValidationOutcome.Ok;
    }
}

public class EmailAddressValidator
{
    public ValidationOutcome Validate(string? email)
    {
        var text = (email ?? "").Trim();
        var at = text.IndexOf('@');
        var valid = at > 0 && at == text.LastIndexOf('@') && text.IndexOf('.', at) > at + 1 && !text.EndsWith('.');
        return valid ? ValidationOutcome.Ok : ValidationOutcome.Fail("email", "Enter a valid e-mail address");
    }
}

public class SearchFilterValidator
{
    private static readonly HashSet<string> SortKeys = new(StringComparer.OrdinalIgnoreCase) { "relevance", "price", "rating", "newest" };

    public string NormaliseSort(string? requested) => requested is not null && SortKeys.Contains(requested) ? requested.ToLowerInvariant() : "relevance";

    public (long? Min, long? Max) PriceRange(long? min, long? max)
    {
        if (min is < 0) min = 0;
        if (min is not null && max is not null && max < min) (min, max) = (max, min);
        return (min, max);
    }
}
