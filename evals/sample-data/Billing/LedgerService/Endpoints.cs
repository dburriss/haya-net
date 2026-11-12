namespace Shop.Billing.LedgerService;

/// <summary>Method names of the gRPC surface, as callers address them.</summary>
public static class LedgerMethods
{
    public const string Service = "billing.Ledger";
    public const string PostEntry = Service + "/PostEntry";
    public const string EntriesFor = Service + "/EntriesFor";
    public const string TrialBalance = Service + "/TrialBalance";
}

public record GrpcCall(string Method, string Caller, object Payload);

public record GrpcStatus(int Code, string Detail)
{
    public static readonly GrpcStatus Ok = new(0, "");
    public static GrpcStatus InvalidArgument(string detail) => new(3, detail);
    public static GrpcStatus NotFound(string detail) => new(5, detail);
    public static GrpcStatus FailedPrecondition(string detail) => new(9, detail);
    public static GrpcStatus Unimplemented(string detail) => new(12, detail);
}

public static class LedgerEndpoints
{
    public static async Task<(GrpcStatus Status, object? Reply)> Dispatch(LedgerService ledger, GrpcCall call, PeriodCalendar calendar)
    {
        switch (call.Method)
        {
            case LedgerMethods.PostEntry when call.Payload is LedgerServiceRequest request:
                if (calendar.IsClosed(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow))
                    return (GrpcStatus.FailedPrecondition("period_closed"), null);
                var reply = await ledger.PostEntry(request);
                return reply.Problem is null ? (GrpcStatus.Ok, reply) : (GrpcStatus.InvalidArgument(reply.Problem), reply);

            case LedgerMethods.EntriesFor when call.Payload is string orderId:
                var entries = await ledger.EntriesFor(orderId);
                return entries.Count == 0 ? (GrpcStatus.NotFound(orderId), null) : (GrpcStatus.Ok, entries);

            default:
                return (GrpcStatus.Unimplemented(call.Method), null);
        }
    }
}
