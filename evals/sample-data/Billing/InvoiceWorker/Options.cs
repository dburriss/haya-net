namespace Shop.Billing.InvoiceWorker;

public class InvoicingOptions
{
    public const string Section = "Invoicing";

    public int PollWaitMs { get; set; } = 1000;
    public int StalledAlertAfterHours { get; set; } = 6;
    public int MaxDeliveries { get; set; } = 5;
    public string DeadLetterTopic { get; set; } = "billing.invoice-worker.dlq";
    public string DefaultLocale { get; set; } = "nl-NL";
}

public class KafkaOptions
{
    public const string Section = "Kafka";

    public string BootstrapServers { get; set; } = "localhost:9092";
    public string GroupId { get; set; } = "invoice-worker-dev";
    public string Topic { get; set; } = "ordering.order-events.v1";
    public bool EnableAutoCommit { get; set; } = false;
}

public class EmailGatewayOptions
{
    public const string Section = "EmailGateway";

    public string BaseUrl { get; set; } = "http://emailgateway.notifications.svc/";
    public int TimeoutSeconds { get; set; } = 10;
}

public class LedgerOptions
{
    public const string Section = "Ledger";

    public string Address { get; set; } = "http://ledgerservice.billing.svc:5001";
    public int DeadlineSeconds { get; set; } = 3;
}

public class InvoiceWorkerSettings
{
    public InvoicingOptions Invoicing { get; set; } = new();
    public KafkaOptions Kafka { get; set; } = new();
    public EmailGatewayOptions EmailGateway { get; set; } = new();
    public LedgerOptions Ledger { get; set; } = new();
    public Dictionary<string, bool> Features { get; set; } = new();
}
