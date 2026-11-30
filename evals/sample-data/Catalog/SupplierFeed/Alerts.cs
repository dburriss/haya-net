using Microsoft.Extensions.Logging;

namespace Shop.Catalog.SupplierFeed;

public record Alert(string Channel, string Text, bool Page);

public class AlertPolicy(AlertOptions options, ReceiptBook receipts, ILogger<AlertPolicy> log)
{
    public Alert? ForOverdue(DeliveryCheck check) =>
        check.Overdue ? new Alert(options.Channel, check.Message, Page: false) : null;

    public Alert? ForRefusals()
    {
        var refused = receipts.ConsecutiveRefusals();
        if (refused == 0) return null;

        log.LogWarning("{Count} supplier files in a row were refused", refused);
        return new Alert(options.Channel, $"{refused} supplier files refused in a row", refused >= options.ConsecutiveRefusalsBeforePaging);
    }
}
