namespace Shop.Ordering.ReturnsApi;

public class OrderServiceRequest
{
    public string OrderId { get; init; } = "";
}

public class RefundServiceRequest
{
    public string OrderId { get; init; } = "";
    public long AmountCents { get; init; }
    public string Reason { get; init; } = "";
}

public class RefundServiceReply
{
    public bool Accepted { get; init; }
}

public class LegacyErpRequest
{
    public string ReturnId { get; init; } = "";
    public string OrderId { get; init; } = "";
    public long AmountCents { get; init; }
}

public static class SoapEnvelope
{
    public static string ReturnSync(LegacyErpRequest request) =>
        $"""
        <soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/">
          <soap:Body>
            <SyncReturn>
              <ReturnId>{request.ReturnId}</ReturnId>
              <OrderId>{request.OrderId}</OrderId>
              <Amount>{request.AmountCents / 100m:0.00}</Amount>
            </SyncReturn>
          </soap:Body>
        </soap:Envelope>
        """;
}
