namespace Shop.Storefront.ContentCms;

public abstract class ContentException(string message) : Exception(message);

public class InvalidStateChangeException(PageState from, PageState to) : ContentException($"A page cannot move from {from} to {to}")
{
    public PageState From { get; } = from;
    public PageState To { get; } = to;
}

public class UploadRejectedException(string reason) : ContentException(reason);

public class SlugTakenException(string slug, string locale) : ContentException($"'{slug}' already exists for {locale}");

public static class ContentErrors
{
    public static int StatusFor(ContentException error) => error switch
    {
        SlugTakenException => 409,
        InvalidStateChangeException => 409,
        UploadRejectedException => 415,
        _ => 400
    };
}
