using System.Runtime.InteropServices;
using VigiaHud.Core.People;

namespace VigiaHud.Console;

/// <summary>
/// Decodes the JPEGs of the recordings with GDI+, which every Windows has, so trying models needs no image package
/// (DECISIONS 029). Windows only, as the owner's PC; on the phone the colours come straight from the camera.
/// </summary>
public static class JpegReader
{
    private const int PixelFormat24BppRgb = 0x21808;
    private const int LockForReading = 1;

    private static readonly Lazy<nint> Gdi = new(() =>
    {
        var input = new StartupInput { Version = 1 };
        Check(GdiplusStartup(out var token, ref input, 0));
        return token;
    });

    public static RgbImage Read(byte[] jpeg)
    {
        ArgumentNullException.ThrowIfNull(jpeg);
        if (!OperatingSystem.IsWindows())
        {
            throw new UsageException("Este comando solo funciona en Windows: usa su lector de JPEG.");
        }

        _ = Gdi.Value;
        var stream = SHCreateMemStream(jpeg, jpeg.Length);
        if (stream == 0)
        {
            throw new InvalidDataException("The JPEG is empty.");
        }

        nint bitmap = 0;
        try
        {
            Check(GdipCreateBitmapFromStream(stream, out bitmap));
            Check(GdipGetImageWidth(bitmap, out var width));
            Check(GdipGetImageHeight(bitmap, out var height));
            var all = new Rectangle { Width = width, Height = height };
            var data = new BitmapData();
            Check(GdipBitmapLockBits(bitmap, ref all, LockForReading, PixelFormat24BppRgb, ref data));
            try
            {
                var rgb = new byte[width * height * 3];
                var row = new byte[width * 3];
                for (var y = 0; y < height; y++)
                {
                    Marshal.Copy(data.Scan0 + (y * data.Stride), row, 0, row.Length);
                    for (var x = 0; x < width; x++)
                    {
                        // GDI+ calls it RGB but stores blue first.
                        var to = ((y * width) + x) * 3;
                        (rgb[to], rgb[to + 1], rgb[to + 2]) = (row[(x * 3) + 2], row[(x * 3) + 1], row[x * 3]);
                    }
                }

                return new RgbImage(width, height, rgb);
            }
            finally
            {
                _ = GdipBitmapUnlockBits(bitmap, ref data);
            }
        }
        finally
        {
            if (bitmap != 0)
            {
                _ = GdipDisposeImage(bitmap);
            }

            Marshal.Release(stream);
        }
    }

    private static void Check(int status)
    {
        if (status != 0)
        {
            throw new InvalidDataException($"Windows could not read the JPEG (GDI+ status {status}).");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInput
    {
        public int Version;
        public nint DebugCallback;
        public int SuppressBackgroundThread;
        public int SuppressExternalCodecs;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle
    {
        public int X;
        public int Y;
        public int Width;
        public int Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapData
    {
        public int Width;
        public int Height;
        public int Stride;
        public int PixelFormat;
        public nint Scan0;
        public nint Reserved;
    }

    [DllImport("shlwapi.dll")]
    private static extern nint SHCreateMemStream(byte[] data, int length);

    [DllImport("gdiplus.dll")]
    private static extern int GdiplusStartup(out nint token, ref StartupInput input, nint output);

    [DllImport("gdiplus.dll")]
    private static extern int GdipCreateBitmapFromStream(nint stream, out nint bitmap);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageWidth(nint image, out int width);

    [DllImport("gdiplus.dll")]
    private static extern int GdipGetImageHeight(nint image, out int height);

    [DllImport("gdiplus.dll")]
    private static extern int GdipBitmapLockBits(nint bitmap, ref Rectangle rectangle, int flags, int format, ref BitmapData data);

    [DllImport("gdiplus.dll")]
    private static extern int GdipBitmapUnlockBits(nint bitmap, ref BitmapData data);

    [DllImport("gdiplus.dll")]
    private static extern int GdipDisposeImage(nint image);
}
