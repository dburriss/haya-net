using System.Net.Http.Json;
using Haya;

[assembly: App(
    Name = "CarrierGateway",
    Description = "Books parcels with carriers",
    System = "Shipping",
    Repository = "shop/carriergateway",
    Owner = "Shipping team",
    Technology = ".NET 10",
    Kind = AppKind.Service,
    Lifecycle = "production",
    Tier = "2",
    Tags = new[] { "shipping", "external-integration" })]

namespace Shop.Shipping.CarrierGateway;

[Responsibility(Description = "Books parcels with DHL and PostNL")]
public class CarrierGateway(DHLClient dhl, PostNLClient postNl)
{
    public async Task<BookingReply> Book(BookingRequest request)
    {
        var problem = BookingValidator.Validate(request);
        if (problem is not null) throw new ArgumentException(problem);

        var first = CarrierRouting.Choose(request);
        try
        {
            return await Send(first, request);
        }
        catch (CarrierUnavailableException)
        {
            var fallback = CarrierRouting.FallbackFor(first, request);
            if (fallback is null) throw;
            return await Send(fallback.Value, request);
        }
    }

    private Task<BookingReply> Send(Carrier carrier, BookingRequest request) =>
        carrier switch
        {
            Carrier.Dhl => dhl.BookParcel(new DhlBooking(request.OrderId, request.WeightKg, request.Destination)),
            _ => postNl.BookParcel(new PostNLBooking(request.OrderId, request.WeightKg, request.Destination))
        };
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "",
    Protocol = "HTTPS",
    DataDescription = "Book parcel",
    Description = "Parcel carrier",
    Name = "",
    System = "DHL",
    Relationship = Relationship.External,
    Repository = "",
    Owner = "")]
public class DHLClient(HttpClient http)
{
    private const int MaxAttempts = 3;
    private static readonly TimeSpan BackoffStep = TimeSpan.FromMilliseconds(500);

    // DHL answers 429 and 5xx while it is busy. Each retry waits one more step than the last.
    public async Task<BookingReply> BookParcel(DhlBooking booking)
    {
        for (var attempt = 1; ; attempt++)
        {
            var response = await http.PostAsJsonAsync("shipments", booking);
            if (response.StatusCode is System.Net.HttpStatusCode.TooManyRequests
                or System.Net.HttpStatusCode.ServiceUnavailable
                or System.Net.HttpStatusCode.GatewayTimeout)
            {
                if (attempt >= MaxAttempts) throw new CarrierUnavailableException("DHL is not accepting bookings");
                await Task.Delay(BackoffStep * attempt);
                continue;
            }

            response.EnsureSuccessStatusCode();
            var reply = await response.Content.ReadFromJsonAsync<DhlReply>()
                        ?? throw new InvalidOperationException("Empty DHL reply");
            return new BookingReply(Carrier.Dhl, reply.TrackingNumber, reply.LabelUrl);
        }
    }
}

[Collaborator(
    Direction = Direction.Downstream,
    Technology = "",
    Protocol = "HTTPS",
    DataDescription = "Book parcel",
    Description = "Parcel carrier",
    Name = "",
    System = "PostNL",
    Relationship = Relationship.External,
    Repository = "",
    Owner = "")]
public class PostNLClient(HttpClient http)
{
    public async Task<BookingReply> BookParcel(PostNLBooking booking)
    {
        var response = await http.PostAsJsonAsync("label", booking);
        if ((int)response.StatusCode >= 500)
            throw new CarrierUnavailableException("PostNL did not accept the label request");
        response.EnsureSuccessStatusCode();

        var reply = await response.Content.ReadFromJsonAsync<PostNLReply>()
                    ?? throw new InvalidOperationException("Empty PostNL reply");
        return new BookingReply(Carrier.PostNl, reply.Barcode, reply.LabelUrl);
    }
}
