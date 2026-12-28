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

    [Fact]
    public void The_bytes_must_match_the_size()
    {
        Assert.Throws<ArgumentException>(() => new RgbImage(3, 2, new byte[17]));
        Assert.Throws<ArgumentOutOfRangeException>(() => new RgbImage(0, 2, []));
    }

    private static RgbImage Image(int width, int height, params int[] pixels) =>
        new(width, height, [.. pixels.SelectMany(p => new[] { (byte)p, (byte)(p + 100), (byte)(p + 200) })]);
}
