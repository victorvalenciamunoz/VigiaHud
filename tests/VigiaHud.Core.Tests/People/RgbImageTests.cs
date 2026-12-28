using VigiaHud.Core.People;

namespace VigiaHud.Core.Tests.People;

public class RgbImageTests
{
    /// <summary>Two rows of three pixels, 1 to 6; each pixel's colours are its number, its number plus 100 and plus 200.</summary>
    private static readonly RgbImage Picture = Image(3, 2, 1, 2, 3, 4, 5, 6);

    [Theory]
    [InlineData(0, 3, 2, new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(90, 2, 3, new[] { 4, 1, 5, 2, 6, 3 })]
    [InlineData(180, 3, 2, new[] { 6, 5, 4, 3, 2, 1 })]
    [InlineData(270, 2, 3, new[] { 3, 6, 2, 5, 1, 4 })]
    public void Turns_clockwise_keeping_each_pixels_colours(int degrees, int width, int height, int[] expected)
    {
        var turned = Picture.Turn(degrees);

        Assert.Equal((width, height), (turned.Width, turned.Height));
        Assert.Equal(Image(width, height, expected).Pixels, turned.Pixels);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(-90)]
    [InlineData(360)]
    public void Only_quarter_turns(int degrees) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Picture.Turn(degrees));

    [Theory]
    // Brightness alone is grey, from black to white.
    [InlineData(0, 128, 128, 0, 0, 0)]
    [InlineData(255, 128, 128, 255, 255, 255)]
    // Pure red, green and blue as a JPEG writes them.
    [InlineData(76, 85, 255, 254, 0, 0)]
    [InlineData(150, 44, 21, 0, 255, 1)]
    [InlineData(29, 255, 107, 0, 0, 254)]
    public void Camera_colours_come_out_as_in_a_jpeg(byte y, byte u, byte v, byte red, byte green, byte blue)
    {
        var image = RgbImage.FromYuv(2, 2, [y, y, y, y], 2, [u], 1, 1, [v], 1, 1);

        Assert.Equal(Enumerable.Repeat(new[] { red, green, blue }, 4).SelectMany(p => p), image.Pixels);
    }

    [Fact]
    public void The_padding_and_the_interleaved_colours_of_the_camera_are_followed()
    {
        // 4x4 with rows of 6; the colours of each 2x2 block share one buffer, as phones give them (V, U, V, U), with rows
        // of 5 and the last one cut short. Only the bottom right block is red.
        byte[] y = [10, 20, 30, 40, 0, 0, 50, 60, 70, 80, 0, 0, 90, 100, 110, 120, 0, 0, 130, 140, 150, 160];
        byte[] vu = [128, 128, 128, 128, 0, 128, 128, 178, 128];

        var image = RgbImage.FromYuv(4, 4, y, 6, vu.AsSpan(1), 5, 2, vu, 5, 2);

        byte[] reds = [.. image.Pixels.Where((_, i) => i % 3 == 0)];
        byte[] blues = [.. image.Pixels.Where((_, i) => i % 3 == 2)];
        // 1.402 x 50 = 70 more red.
        Assert.Equal([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 180, 190, 130, 140, 220, 230], reds);
        Assert.Equal([10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 110, 120, 130, 140, 150, 160], blues);
    }

    [Fact]
    public void The_bytes_must_match_the_size()
    {
        Assert.Throws<ArgumentException>(() => new RgbImage(3, 2, new byte[17]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RgbImage(0, 2, []));
    }

    private static RgbImage Image(int width, int height, params int[] pixels) =>
        new(width, height, [.. pixels.SelectMany(p => new[] { (byte)p, (byte)(p + 100), (byte)(p + 200) })]);
}
