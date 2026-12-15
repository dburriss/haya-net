using System.Text.RegularExpressions;

namespace Shop.Ordering.CheckoutApi;

public class CheckoutValidator
{
    private static readonly Regex TokenFormat = new("^tok_[A-Za-z0-9]{16,64}$", RegexOptions.Compiled);

    public string? Validate(string basketId, string paymentToken)
    {
        if (string.IsNullOrWhiteSpace(basketId)) return "A basket id is required";
        if (!TokenFormat.IsMatch(paymentToken)) return "The payment token is malformed";
        return null;
    }

    public string? ValidateAmount(long amountCents) =>
        amountCents <= 0 ? "The basket is empty" : null;

    public string? ValidateTotal(Money total) => ValidateAmount(total.ToCents());
}
