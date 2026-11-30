# ImageService

Resizes product pictures on demand and serves them. The first request for a size renders it from the original and stores
the result; later requests are answered from the bucket.

## Behaviour worth knowing

- Requested widths are snapped to a fixed set of sizes so the bucket does not fill up with every width a template invents.
- Small originals are never enlarged.
- Thumbnails are encoded harder than large pictures.
- The format follows the `Accept` header: AVIF, then WebP, then JPEG.

## Limits

Originals above the configured size are refused. The production limit is lower than the default because the encoder
runs in a container with 512 MB of memory.
