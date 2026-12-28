using VigiaHud.Core.People;

namespace VigiaHud.Core.Tests.People;

/// <summary>
/// What the detector gives the network and how it reads the answer, with a fake network of 64x32: 32 cells of 8 pixels,
/// 8 of 16 and 2 of 32, so 42 candidates. That the real model still sees what it saw is checked with <c>personas</c>
/// over the recordings (docs/STATUS.md): they show the inside of a home and stay out of the repo.
/// </summary>
public class YoloxPersonDetectorTests
{
    private const int Width = 64;
    private const int Height = 32;
    private const int Candidates = 42;
    private const int Blue = 0;
    private const int Green = 1;
    private const int Red = 2;

    private readonly FakeNetwork _network = new(Width, Height);

    [Fact]
    public void Without_candidates_there_is_nobody()
    {
        Assert.Equal(0, Score(Flat(64, 32)));
    }

    [Fact]
    public void The_surest_person_counts_wherever_it_is()
    {
        _network.Candidate(0, objectness: 0.5f, person: 0.5f);
        _network.Candidate(41, objectness: 0.9f, person: 0.8f);
        _network.Candidate(20, objectness: 0.6f, person: 0.9f);

        Assert.Equal(0.72f, Score(Flat(64, 32)), 5);
    }

    [Fact]
    public void Something_that_is_not_a_person_does_not_count()
    {
        // A sure cat (kind 15 of COCO), hardly a person; and a sure person where there is hardly anything.
        _network.Candidate(3, objectness: 0.95f, person: 0.02f, (15, 0.99f));
        _network.Candidate(4, objectness: 0.03f, person: 0.99f);

        Assert.InRange(Score(Flat(64, 32)), 0, 0.03f);
    }

    [Fact]
    public void The_box_is_not_mistaken_for_a_score()
    {
        for (var i = 0; i < 4; i++)
        {
            _network.Output[i] = 400;
        }

        Assert.Equal(0, Score(Flat(64, 32)));
    }

    [Fact]
    public void Blue_goes_first_and_the_values_are_not_scaled()
    {
        Score(Flat(64, 32, red: 200, green: 90, blue: 10));

        Assert.All(_network.Plane(Red), v => Assert.Equal(200, v));
        Assert.All(_network.Plane(Green), v => Assert.Equal(90, v));
        Assert.All(_network.Plane(Blue), v => Assert.Equal(10, v));
    }

    [Theory]
    // Upright, as the phone's photos: 24x32 of picture, and grey to its right.
    [InlineData(240, 320, 24, 32)]
    // Wide: 64x16, and grey below.
    [InlineData(320, 80, 64, 16)]
    // Smaller than the input: enlarged.
    [InlineData(8, 8, 32, 32)]
    // So thin that it would vanish.
    [InlineData(1000, 1, 64, 1)]
    public void The_picture_keeps_its_shape_and_the_rest_is_grey(int width, int height, int fittedWidth, int fittedHeight)
    {
        Score(Flat(width, height, red: 200, green: 200, blue: 200));

        foreach (var channel in new[] { Blue, Green, Red })
        {
            var plane = _network.Plane(channel);
            for (var y = 0; y < Height; y++)
            {
                for (var x = 0; x < Width; x++)
                {
                    Assert.Equal(x < fittedWidth && y < fittedHeight ? 200 : YoloxPersonDetector.Padding, plane[(y * Width) + x]);
                }
            }
        }
    }

    [Fact]
    public void A_picture_of_the_models_size_goes_in_untouched_row_by_row()
    {
        var random = new Random(7);
        var pixels = new byte[Width * Height * 3];
        random.NextBytes(pixels);

        Score(new RgbImage(Width, Height, pixels));

        Assert.Equal(pixels.Where((_, i) => i % 3 == 0).Select(p => (float)p), _network.Plane(Red));
        Assert.Equal(pixels.Where((_, i) => i % 3 == 2).Select(p => (float)p), _network.Plane(Blue));
    }

    [Fact]
    public void Shrinking_mixes_the_neighbours_across_and_down()
    {
        // Twice the input: each new pixel falls in the middle of four old ones, 10, 20, 30 and 41, and is rounded (25.25).
        var image = Pattern(128, 64, (x, y) => (x % 2, y % 2) switch { (0, 0) => 10, (1, 0) => 20, (0, 1) => 30, _ => 41 });

        Score(image);

        Assert.All(_network.Plane(Green), v => Assert.Equal(25, v));
    }

    [Fact]
    public void Enlarging_goes_smoothly_from_one_pixel_to_the_next_and_keeps_the_edges()
    {
        // Two columns, 0 and 100, over 64: each old pixel covers 32 new ones, centred on 15.5 and 47.5.
        Score(Pattern(2, 1, (x, _) => (byte)(x * 100)));

        var row = _network.Plane(Red)[..Width];
        Assert.Equal((0f, 0f, 2f, 48f, 52f, 98f, 100f, 100f), (row[0], row[15], row[16], row[31], row[32], row[47], row[48], row[63]));
        Assert.Equal(row.Order(), row);
    }

    [Fact]
    public void Nothing_of_one_picture_is_left_for_the_next()
    {
        Score(Flat(64, 32, red: 200, green: 200, blue: 200));
        Score(Flat(8, 8, red: 50, green: 50, blue: 50));

        Assert.Equal([50f, YoloxPersonDetector.Padding], _network.Plane(Red).Distinct());
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, -1)]
    [InlineData(64, 40)]
    public void A_model_with_another_kind_of_input_is_refused(int width, int height) =>
        Assert.Throws<ArgumentException>(() => new YoloxPersonDetector(new FakeNetwork(width, height)));

    [Fact]
    public void A_model_with_another_kind_of_answer_is_refused()
    {
        _network.Output = new float[Candidates * 80];

        Assert.Throws<InvalidDataException>(() => Score(Flat(64, 32)));
    }

    [Fact]
    public void An_answer_that_is_not_a_number_is_a_fault_not_an_empty_room()
    {
        _network.Candidate(0, objectness: float.NaN, person: 0.5f);
        _network.Candidate(1, objectness: 0.9f, person: 0.9f);

        Assert.Throws<InvalidDataException>(() => Score(Flat(64, 32)));
    }

    private float Score(RgbImage image) => new YoloxPersonDetector(_network).Score(image);

    private static RgbImage Flat(int width, int height, byte red = 0, byte green = 0, byte blue = 0) =>
        new(width, height, [.. Enumerable.Range(0, width * height).SelectMany(_ => new[] { red, green, blue })]);

    private static RgbImage Pattern(int width, int height, Func<int, int, byte> level) =>
        new(width, height, [.. from y in Enumerable.Range(0, height)
                               from x in Enumerable.Range(0, width)
                               from _ in Enumerable.Range(0, 3)
                               select level(x, y)]);

    /// <summary>Keeps what it was given, and answers what the test wrote.</summary>
    private sealed class FakeNetwork(int width, int height) : INeuralNetwork
    {
        private float[] _given = [];

        public int InputWidth => width;

        public int InputHeight => height;

        public float[] Output { get; set; } = new float[Candidates * YoloxPersonDetector.ValuesPerCandidate];

        public void Candidate(int index, float objectness, float person, params (int Kind, float Value)[] others)
        {
            var at = index * YoloxPersonDetector.ValuesPerCandidate;
            Output[at + YoloxPersonDetector.Objectness] = objectness;
            Output[at + YoloxPersonDetector.Person] = person;
            foreach (var (kind, value) in others)
            {
                Output[at + YoloxPersonDetector.Person + kind] = value;
            }
        }

        public float[] Run(float[] input)
        {
            _given = [.. input];
            return Output;
        }

        public float[] Plane(int channel) => _given[(channel * width * height)..((channel + 1) * width * height)];
    }
}
