namespace Shop.Billing.PaymentGateway;

public enum DeclineKind
{
    None,
    Soft,
    Hard
}

/// <summary>Sorts provider response codes into the ones worth another attempt and the ones that are final.</summary>
public static class DeclineClassifier
{
    // ISO 8583 style codes from the card network: 51 insufficient funds, 91 issuer unavailable, 96 system malfunction.
    private static readonly HashSet<string> SoftNetworkCodes = ["51", "91", "96"];
    private static readonly HashSet<string> SoftProviderCodes = ["issuer_not_available", "processing_error", "try_again_later"];

    public static DeclineKind Classify(string network, string? code)
    {
        if (string.IsNullOrEmpty(code) || code == "00") return DeclineKind.None;
        var soft = network == Networks.Visa ? SoftNetworkCodes.Contains(code) : SoftProviderCodes.Contains(code);
        return soft ? DeclineKind.Soft : DeclineKind.Hard;
    }

    public static string Normalise(string? code) => string.IsNullOrWhiteSpace(code) ? "declined" : code.Trim().ToLowerInvariant();
}
