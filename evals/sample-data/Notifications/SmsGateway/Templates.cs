namespace Shop.Notifications.SmsGateway;

public record SmsTemplate(string Id, string Text, SmsCategory Category);

/// <summary>Canned bodies other teams can ask for by id instead of sending their own wording.</summary>
public static class SmsTemplates
{
    private static readonly Dictionary<string, SmsTemplate> Catalogue = new()
    {
        ["delivery-today"] = new("delivery-today", "Your order {orderId} arrives today between {from} and {to}.", SmsCategory.Transactional),
        ["delivery-missed"] = new("delivery-missed", "We missed you with order {orderId}. A new attempt is planned for {date}.", SmsCategory.Transactional),
        ["pickup-ready"] = new("pickup-ready", "Order {orderId} is ready for pickup. Bring your ID.", SmsCategory.Transactional),
        ["weekend-sale"] = new("weekend-sale", "Weekend sale: {discount} off {category}.", SmsCategory.Promotional)
    };

    public static SmsTemplate Get(string id) =>
        Catalogue.TryGetValue(id, out var template) ? template : throw new KeyNotFoundException($"No sms template {id}");

    public static string Render(string id, IReadOnlyDictionary<string, string> values)
    {
        var text = Get(id).Text;
        foreach (var (name, value) in values)
            text = text.Replace("{" + name + "}", value.Trim());
        return text;
    }

    public static IEnumerable<string> Missing(string id, IReadOnlyDictionary<string, string> values)
    {
        var text = Get(id).Text;
        return values.Keys.Concat(new[] { "orderId", "from", "to", "date", "discount", "category" })
            .Distinct()
            .Where(k => text.Contains("{" + k + "}") && !values.ContainsKey(k));
    }
}

public static class SmsTemplateChecks
{
    public static IReadOnlyList<string> Validate(string id, IReadOnlyDictionary<string, string> values)
    {
        var problems = new List<string>();
        problems.AddRange(SmsTemplates.Missing(id, values).Select(m => $"Value for {m} is missing"));

        var body = SmsTemplates.Render(id, values);
        if (body.Length > SmsRequestValidator.MaxBodyLength)
            problems.Add("Rendered body is too long");
        return problems;
    }
}
