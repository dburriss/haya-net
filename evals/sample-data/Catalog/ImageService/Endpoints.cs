namespace Shop.Catalog.ImageService;

public record ImageRoute(string Verb, string Template, Func<IReadOnlyDictionary<string, string>, Task<ImageResponse>> Handle);

public static class ImageEndpoints
{
    public static IReadOnlyList<ImageRoute> Map(ImageService service, ImageResponseMapper mapper) => new[]
    {
        new ImageRoute("GET", "/i/{id}", async args =>
        {
            var width = args.TryGetValue("w", out var w) && int.TryParse(w, out var n) ? n : 480;
            var format = FormatNegotiation.Choose(args.GetValueOrDefault("accept"));
            var spec = new ImageSpec(args["id"], width, format);
            return mapper.ToResponse(spec, await service.Resize(spec.ImageId, spec.Width));
        })
    };
}
