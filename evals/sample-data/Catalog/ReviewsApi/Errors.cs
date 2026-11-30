namespace Shop.Catalog.ReviewsApi;

public class ReviewsException(string message, int status) : Exception(message)
{
    public int Status { get; } = status;
}

public class TooManyReviewsException() : ReviewsException("You are submitting reviews too quickly", 429);

public class ReviewNotFoundException(string id) : ReviewsException($"No review {id}", 404);

public class VoteRefusedException(string reason) : ReviewsException(reason, 409);
