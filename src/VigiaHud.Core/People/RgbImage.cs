namespace VigiaHud.Core.People;

/// <summary>
/// A colour picture, three bytes per pixel (red, green, blue), row after row: what the person model looks at. Where it
/// comes from is the caller's business: a JPEG on the PC, the camera's planes on the phone.
/// </summary>
public sealed class RgbImage
{
    public RgbImage(int width, int height, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (pixels.Length != width * height * 3)
        {
            throw new ArgumentException($"A {width}x{height} colour image has {width * height * 3} bytes, not {pixels.Length}.", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    /// <summary>
    /// From the three planes a camera gives (Android's YUV_420_888): brightness for every pixel and two colours for every
    /// block of 2x2, each plane with its own distance between rows and between pixels. The same sums as a JPEG, so the
    /// model sees on the phone the colours it saw in the recordings. The last row of a plane may come without padding.
    /// </summary>
    public static RgbImage FromYuv(
        int width, int height,
        ReadOnlySpan<byte> y, int yRowStride,
        ReadOnlySpan<byte> u, int uRowStride, int uPixelStride,
        ReadOnlySpan<byte> v, int vRowStride, int vPixelStride)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        var pixels = new byte[width * height * 3];
        var to = 0;
        for (var row = 0; row < height; row++)
        {
            var light = y.Slice(row * yRowStride, width);
            var uRow = u[(row / 2 * uRowStride)..];
            var vRow = v[(row / 2 * vRowStride)..];
            for (var x = 0; x < width; x++)
            {
                // Whole numbers, with 16 bits for the decimals: 1.402, 0.344136, 0.714136 and 1.772.
                var l = (light[x] << 16) + 32768;
                var blue = uRow[x / 2 * uPixelStride] - 128;
                var red = vRow[x / 2 * vPixelStride] - 128;
                pixels[to++] = Level(l + (91881 * red));
                pixels[to++] = Level(l - (22554 * blue) - (46802 * red));
                pixels[to++] = Level(l + (116130 * blue));
            }
        }

        return new RgbImage(width, height, pixels);
    }

    private static byte Level(int value) => (byte)Math.Clamp(value >> 16, 0, 255);

    /// <summary>
    /// Turned clockwise by 0, 90, 180 or 270 degrees. The model knows people standing up, not lying down: unturned, it
    /// sees a third as many (DECISIONS 029).
    /// </summary>
    public RgbImage Turn(int degrees)
    {
        if (degrees == 0)
        {
            return this;
        }

        var (width, height) = degrees switch
        {
            90 or 270 => (Height, Width),
            180 => (Width, Height),
            _ => throw new ArgumentOutOfRangeException(nameof(degrees), degrees, "A quarter turn: 0, 90, 180 or 270."),
        };
        var turned = new byte[Pixels.Length];
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < Width; x++)
            {
                var (toX, toY) = degrees switch
                {
                    90 => (Height - 1 - y, x),
                    180 => (Width - 1 - x, Height - 1 - y),
                    _ => (y, Width - 1 - x),
                };
                var from = ((y * Width) + x) * 3;
                var to = ((toY * width) + toX) * 3;
                turned[to] = Pixels[from];
                turned[to + 1] = Pixels[from + 1];
                turned[to + 2] = Pixels[from + 2];
            }
        }

        return new RgbImage(width, height, turned);
    }
}
