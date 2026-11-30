namespace Shop.Ordering.OrderEvents;

public record TopicConfig(string Name, int Partitions, int ReplicationFactor, Dictionary<string, string> Settings);

public static class TopicDefinitions
{
    public static TopicConfig Main { get; } = new(
        OrderEvents.Topic,
        OrderEvents.Partitions,
        3,
        new Dictionary<string, string>
        {
            ["retention.ms"] = ((long)OrderEvents.Retention.TotalMilliseconds).ToString(),
            ["min.insync.replicas"] = "2",
            ["cleanup.policy"] = "delete",
            ["compression.type"] = "zstd"
        });

    public static TopicConfig DeadLetter { get; } = new(
        "ordering.order-events.v1.dlq",
        3,
        3,
        new Dictionary<string, string> { ["retention.ms"] = ((long)TimeSpan.FromDays(30).TotalMilliseconds).ToString() });

    public static IEnumerable<TopicConfig> All() => new[] { Main, DeadLetter };
}

public record ConsumerGroup(string Id, string Owner, string Purpose);

/// <summary>Groups that are known to read the topic. New consumers are added here when they are approved.</summary>
public static class ConsumerRegistry
{
    public static IReadOnlyList<ConsumerGroup> Known { get; } = new[]
    {
        new ConsumerGroup("ordering-readmodel-v3", "Ordering team", "Projects orders into the view database"),
        new ConsumerGroup("analytics-order-feed", "Analytics team", "Loads orders into the warehouse"),
        new ConsumerGroup("invoicing-order-events", "Billing team", "Creates invoices once an order is paid"),
        new ConsumerGroup("shipping-order-events", "Shipping team", "Creates shipments for placed orders")
    };

    public static bool IsKnown(string groupId) => Known.Any(g => g.Id == groupId);
}

public static class SchemaVersions
{
    public const int Current = 1;
    public static readonly int[] Supported = [1];

    public static bool Accepts(int version) => Supported.Contains(version);
}

public static class HeaderNames
{
    public const string SchemaVersion = "schema-version";
    public const string CorrelationId = "correlation-id";
    public const string Producer = "producer";
}

public static class KeyRules
{
    public static string Validate(string orderId) =>
        Guid.TryParse(orderId, out _) ? orderId : throw new ArgumentException("An order id must be a guid", nameof(orderId));

    public static int PartitionFor(string orderId) =>
        (int)((uint)orderId.GetHashCode() % OrderEvents.Partitions);

    [Obsolete("The v0 topic keyed by customer; v1 keys by order id.")]
    public static string LegacyKey(string customerId) => customerId;
}

public static class EventSamples
{
    public static IEnumerable<string> All() => OrderEvents.Types.Select(t =>
        EnvelopeSerializer.Serialize(t.Name, "00000000-0000-0000-0000-000000000001", new { Sample = true }));
}

public record AclRule(string Principal, string Operation, string Resource);

public static class TopicAcls
{
    public static IReadOnlyList<AclRule> Rules { get; } = new[]
    {
        new AclRule("User:orderservice", "Write", OrderEvents.Topic),
        new AclRule("User:orderreadmodel", "Read", OrderEvents.Topic),
        new AclRule("User:analytics", "Read", OrderEvents.Topic),
        new AclRule("User:invoicing", "Read", OrderEvents.Topic),
        new AclRule("User:shipping", "Read", OrderEvents.Topic)
    };
}

public record EventDoc(string Type, string[] RequiredFields, string[] OptionalFields);

public static class EventDocs
{
    public static IReadOnlyList<EventDoc> All { get; } = new[]
    {
        new EventDoc("OrderPlaced", ["CustomerId", "Total", "Currency"], ["Lines"]),
        new EventDoc("OrderCancelled", [], ["Reason"]),
        new EventDoc("OrderReturned", ["ReturnId"], ["RefundCents"])
    };

    public static EventDoc? For(string type) => All.FirstOrDefault(d => d.Type == type);

    public static bool HasRequired(string type, IEnumerable<string> present) =>
        For(type) is { } doc && doc.RequiredFields.All(present.Contains);
}

public static class Compatibility
{
    public static bool IsBackwardCompatible(EventDoc old, EventDoc updated) =>
        old.RequiredFields.All(updated.RequiredFields.Contains) || updated.RequiredFields.Length <= old.RequiredFields.Length;

    public static IEnumerable<string> AddedRequired(EventDoc old, EventDoc updated) =>
        updated.RequiredFields.Except(old.RequiredFields);
}

public static class SizeLimits
{
    public const int MaxMessageBytes = 512 * 1024;
    public const int WarnMessageBytes = 64 * 1024;

    public static bool TooLarge(string payload) => System.Text.Encoding.UTF8.GetByteCount(payload) > MaxMessageBytes;
}

public static class ProducerSettings
{
    public const string Acks = "all";
    public const bool EnableIdempotence = true;
    public const int LingerMs = 5;
    public const int MessageTimeoutMs = 30_000;

    public static IReadOnlyDictionary<string, string> ToConfig() => new Dictionary<string, string>
    {
        ["acks"] = Acks,
        ["enable.idempotence"] = EnableIdempotence ? "true" : "false",
        ["linger.ms"] = LingerMs.ToString(),
        ["message.timeout.ms"] = MessageTimeoutMs.ToString()
    };
}

public static class ConsumerSettings
{
    public const string AutoOffsetReset = "earliest";
    public const bool EnableAutoCommit = false;
    public const int SessionTimeoutMs = 45_000;
    public const int MaxPollIntervalMs = 300_000;
}

public static class Lifecycle
{
    public static string Describe(string type) => type switch
    {
        "OrderPlaced" => "first event of every order",
        "OrderCancelled" => "terminal for the order unless a new order is placed",
        "OrderReturned" => "emitted after delivery only",
        _ => "unknown"
    };
}
