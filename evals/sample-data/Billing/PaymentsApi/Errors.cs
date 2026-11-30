namespace Shop.Billing.PaymentsApi;

public abstract class PaymentException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

public class InvalidPaymentException(string code) : PaymentException(code, $"Payment rejected: {code}");

public class UpstreamUnavailableException(string upstream, Exception inner) : PaymentException("gateway_error", $"{upstream} is not answering")
{
    public string Upstream { get; } = upstream;
    public Exception Cause { get; } = inner;
}

public static class ErrorTranslator
{
    public static ProblemBody ToProblem(Exception ex) => ex switch
    {
        PaymentException p => new ProblemBody(p.Code, p.Message),
        TimeoutException => new ProblemBody("gateway_error", "The upstream timed out."),
        _ => new ProblemBody("internal_error", "Something went wrong.")
    };
}
