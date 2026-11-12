namespace Shop.Warehouse.StockReservation;

public enum ReservationFailure
{
    EmptyOrder,
    TooManyLines,
    QuantityTooLarge,
    ShortStock,
    StoreUnavailable
}

public class ReservationException(ReservationFailure failure, string message) : Exception(message)
{
    public ReservationFailure Failure { get; } = failure;
}

public static class ReservationMessages
{
    public static string For(ReservationFailure failure) => failure switch
    {
        ReservationFailure.EmptyOrder => "The order has no lines to hold",
        ReservationFailure.TooManyLines => "The order has more lines than can be held at once",
        ReservationFailure.QuantityTooLarge => "A line asks for more units than a single hold allows",
        ReservationFailure.ShortStock => "Not enough free stock",
        _ => "The stock store did not answer"
    };
}
