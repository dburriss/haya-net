
public interface IMessageBroker
{
    Task PublishAsync(string topic, string message);
}

public class RabbitMqBroker : IMessageBroker
{
    // RabbitMQ at amqp://rabbit.internal:5672, exchange "payments.completed"
    public Task PublishAsync(string topic, string message) => Task.CompletedTask;
}

public class PaymentCompletedPublisher(IMessageBroker broker)
{
    public Task Publish(string orderId) => broker.PublishAsync("payments.completed", orderId);
}
