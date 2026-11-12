namespace Shop.Billing.InvoiceWorker;

public class InvoiceException(string message, Exception? inner = null) : Exception(message, inner);

public class MalformedEventException(string key) : InvoiceException($"Event {key} is not an order event we understand");

public class MailRejectedException(string recipient, int status) : InvoiceException($"Mail to {recipient} rejected with {status}")
{
    public int Status { get; } = status;

    public bool IsPermanent => Status is >= 400 and < 500 and not 408 and not 429;
}
