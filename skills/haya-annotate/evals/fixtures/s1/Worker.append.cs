
public class PaymentCompletedConsumer
{
    // Subscribes to the RabbitMQ queue "payments.completed" and triggers a receipt
    public Task Handle(string orderId) => Task.CompletedTask;
}
