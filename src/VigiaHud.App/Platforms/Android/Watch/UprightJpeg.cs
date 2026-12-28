using Android.Graphics;

namespace VigiaHud.App.Platforms.Android.Watch;

/// <summary>A stream photo, which comes lying on its side as the sensor sees it, stood up for a person to look at.</summary>
public static class UprightJpeg
{
    private const int Quality = 85;

    /// <param name="turn">Quarter turns clockwise, in degrees.</param>
    public static byte[] Turn(byte[] jpeg, int turn)
    {
        if (turn == 0)
        {
            return jpeg;
        }

        using var lying = BitmapFactory.DecodeByteArray(jpeg, 0, jpeg.Length) ?? throw new InvalidOperationException("The photo could not be read.");
        using var rotation = new Matrix();
        rotation.PostRotate(turn);
        using var upright = Bitmap.CreateBitmap(lying, 0, 0, lying.Width, lying.Height, rotation, filter: false)!;
        using var output = new MemoryStream();
        upright.Compress(Bitmap.CompressFormat.Jpeg!, Quality, output);
        return output.ToArray();
    }
}
