namespace Shop.Ordering.ReturnsApi;

public record RequestReturnBody(string OrderId, string Reason);

public record ReturnResponse(string Id, string State, string? Message);

public record HttpReply(int Status, ReturnResponse? Body);

/// <summary>Translates the HTTP request for the entry class and its result back.</summary>
public static class ReturnEndpoints
{
    public static async Task<HttpReply> Post(ReturnsApi returns, RequestReturnBody body)
    {
        if (string.IsNullOrWhiteSpace(body.OrderId)) return new HttpReply(400, null);
        try
        {
            var result = await returns.RequestReturn(body.OrderId, body.Reason);
            return new HttpReply(StatusFor(result.State), ReturnMapper.ToResponse(result));
        }
        catch (KeyNotFoundException)
        {
            return new HttpReply(404, null);
        }
    }

    public static int StatusFor(ReturnState state) => state switch
    {
        ReturnState.Rejected => 422,
        ReturnState.Refunded => 201,
        _ => 202
    };
}

public static class ReturnMapper
{
    public static ReturnResponse ToResponse(ReturnRequest request) =>
        new(request.Id, request.State.ToString(), request.Note);

    public static ReturnSummary ToSummary(ReturnRequest request, long refundCents) =>
        new(request.Id, request.OrderId, request.Reason.ToString(), refundCents);

    public static ReturnView ToView(ReturnRequest request, IReadOnlyList<string> timeline) =>
        new(request.Id, request.State.ToString(), timeline);
}

public record ReturnSummary(string Id, string OrderId, string Reason, long RefundCents);

public record ReturnView(string Id, string State, IReadOnlyList<string> Timeline);

public record OrderView(string OrderId, string Status);

public record OrderSummary(string OrderId, long TotalCents);
