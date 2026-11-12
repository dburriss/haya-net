namespace Shop.Shipping.CarrierGateway;

public record QuoteResponse(string Carrier, decimal Total, bool Remote);

public record LabelResponse(string TrackingNumber, string Url, string ContentType);

/// <summary>Request handlers for the endpoints that are not the booking itself: quotes, label reprints and booking look-ups.</summary>
public class CarrierEndpointHandlers(RateCard rates, LabelCache labels, IBookingLog log, CarrierOptions options)
{
    public (int Status, object Body) Quote(BookingRequest request)
    {
        var problem = BookingValidator.Validate(request);
        if (problem is not null) return (400, new { problem });

        var normalised = request.WithPostalCodeNormalised();
        if (options.Flags.ValidatePostalCodes && !PostalCodes.IsValid(normalised.Destination.CountryCode, normalised.Destination.PostalCode))
            return (400, new { problem = new InvalidPostalCodeException(normalised.Destination.CountryCode, normalised.Destination.PostalCode).Message });

        var carrier = CarrierRouting.Choose(normalised);
        var quote = rates.Quote(carrier, normalised);
        return (200, new QuoteResponse(carrier.Code(), quote.Total, rates.IsRemote(normalised.Destination)));
    }

    public (int Status, object Body) Label(string trackingNumber)
    {
        try
        {
            var url = labels.Find(trackingNumber);
            return (200, new LabelResponse(trackingNumber, url, LabelFormats.ContentType(options.Labels.Format)));
        }
        catch (Exception ex) when (ex is LabelExpiredException or KeyNotFoundException)
        {
            return (CarrierProblems.StatusFor(ex), new { error = ex.Message });
        }
    }

    public async Task<BookingView?> Booking(string orderId, CancellationToken ct = default)
    {
        var row = await log.Find(orderId, ct);
        return row is null ? null : BookingMapper.ToView(BookingMapper.ToSummary(row));
    }
}

public static class CarrierRoutes
{
    public const string Book = "bookings";
    public const string Quote = "quotes";
    public const string Label = "labels/{trackingNumber}";
    public const string Tracking = "tracking/{trackingNumber}";
}

public static class WeightClasses
{
    public static string Of(decimal kg) => kg switch
    {
        <= 2m => "letterbox",
        <= 10m => "small",
        <= 23m => "medium",
        <= 30m => "large",
        _ => "freight"
    };
}
