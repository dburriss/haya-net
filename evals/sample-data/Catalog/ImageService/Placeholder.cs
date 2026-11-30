using ImageMagick;

namespace Shop.Catalog.ImageService;

public class PlaceholderMaker(PlaceholderOptions options)
{
    public byte[] Make(byte[] original)
    {
        var image = new MagickImage(original);
        image.Resize(options.Width, 0);
        image.Quality = options.Quality;
        return image.ToByteArray();
    }

    public string AsDataUri(byte[] original) =>
        $"data:image/webp;base64,{Convert.ToBase64String(Make(original))}";
}
