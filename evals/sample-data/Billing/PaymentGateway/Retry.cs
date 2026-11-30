namespace Shop.Billing.PaymentGateway;

public class RetryPolicy(CardOptions options)
{
    public int Attempts => options.CaptureRetries + 1;

    public TimeSpan DelayBefore(int attempt, Random? random = null)
    {
        var baseMs = options.RetryBaseDelayMs * Math.Pow(2, attempt - 1);
        var jitter = (random ?? Random.Shared).NextDouble() * 0.25 * baseMs;
        return TimeSpan.FromMilliseconds(baseMs + jitter);
    }

    public async Task<T> Run<T>(Func<Task<T>> action, Func<T, bool> isFinal)
    {
        T result = default!;
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            result = await action();
            if (isFinal(result)) return result;
            if (attempt < Attempts) await Task.Delay(DelayBefore(attempt));
        }
        return result;
    }
}
