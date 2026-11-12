namespace Shop.Notifications.SmsGateway;

public record SegmentCount(int Segments, bool Unicode, int Characters);

/// <summary>Works out how many billable parts a body will become.</summary>
public static class SegmentCounter
{
    private const string Gsm7Basic =
        "@£$¥èéùìòÇ\nØø\rÅåΔ_ΦΓΛΩΠΨΣΘΞÆæßÉ !\"#¤%&'()*+,-./0123456789:;<=>?¡ABCDEFGHIJKLMNOPQRSTUVWXYZÄÖÑÜ§¿abcdefghijklmnopqrstuvwxyzäöñüà";

    // A single unicode (UCS-2) part holds 70 characters, and 67 each once it is split.
    public const int UnicodeSingle = 70;
    public const int UnicodeConcatenated = 67;
    public const int Gsm7Single = 160;
    public const int Gsm7Concatenated = 153;

    public static bool IsGsm7(string body) => body.All(c => Gsm7Basic.Contains(c));

    public static SegmentCount Count(string body)
    {
        var unicode = !IsGsm7(body);
        var single = unicode ? UnicodeSingle : Gsm7Single;
        var each = unicode ? UnicodeConcatenated : Gsm7Concatenated;
        var segments = body.Length <= single ? 1 : (int)Math.Ceiling(body.Length / (double)each);
        return new SegmentCount(segments, unicode, body.Length);
    }
}

public static class OptOut
{
    // Replies that switch texting off. Dutch and English, matched on the trimmed upper-case reply.
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "STOP", "STOPALL", "UNSUBSCRIBE", "AFMELDEN", "STOPPEN"
    };

    public static bool IsOptOutReply(string reply) => Keywords.Contains(reply.Trim());

    public const string Footer = " Reply STOP to opt out.";
}

public static class SenderIds
{
    public static string For(SmsCategory category, SmsOptions options) =>
        category == SmsCategory.Promotional ? options.Senders.Promotional : options.Senders.Transactional;
}
