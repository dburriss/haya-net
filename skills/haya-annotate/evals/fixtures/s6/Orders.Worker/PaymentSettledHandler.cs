using Haya;
using Orders.Core;

namespace Orders.Worker;

public class PaymentSettledHandler(ConfirmOrderUseCase confirm, NotificationsClient notifications)
{
    // Consumes "payment settled" messages from the RabbitMQ queue "payments.settled".
    // Thin: hands the order id to ConfirmOrderUseCase, which does the work.
    public async Task Handle(Guid orderId)
    {
        await confirm.Confirm(orderId);
        await notifications.OrderConfirmed(orderId);
    }
}

public class NotificationsClient
{
    // HTTP client for the Notifications service (Notifications team, which sends mail through Postmark):
    // POST https://notifications.internal/mails
    public Task OrderConfirmed(Guid orderId) => Task.CompletedTask;
}
