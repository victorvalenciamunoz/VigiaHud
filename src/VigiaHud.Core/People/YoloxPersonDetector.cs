namespace VigiaHud.Core.People;

/// <summary>
/// Says how sure a YOLOX model is that there is somebody in a picture (YOLOX-Nano, chosen in DECISIONS 029). It gives
/// the model the picture as it was trained: fitted into the input keeping its shape, from the top left corner, the rest
/// grey, blue first, 0 to 255. Where the person is does not matter for an alarm, so the boxes are not read. Not for
/// several threads at once: the input is kept from one picture to the next.
/// </summary>
public sealed class YoloxPersonDetector
{
    /// <summary>What YOLOX fills the uncovered part of the input with.</summary>
    public const byte Padding = 114;

    /// <summary>Each candidate: its box (4), whether there is anything in it (1) and the 80 kinds of thing of COCO.</summary>
    public const int ValuesPerCandidate = 85;

    /// <summary>Where a candidate says whether there is anything in its box.</summary>
    public const int Objectness = 4;

    /// <summary>Where it says whether that is a person, the first of the 80 kinds.</summary>
    public const int Person = 5;

    /// <summary>The model looks for things on three grids, with cells of these many pixels: one candidate per cell.</summary>
    private static readonly int[] CellSizes = [8, 16, 32];

    private readonly INeuralNetwork _network;
    private readonly int _width;
    private readonly int _height;
    private readonly int _candidates;
    private readonly float[] _input;

    public YoloxPersonDetector(INeuralNetwork network)
    {
        ArgumentNullException.ThrowIfNull(network);
        _network = network;
        (_width, _height) = (network.InputWidth, network.InputHeight);
        var largest = CellSizes[^1];
        if (_width <= 0 || _height <= 0 || _width % largest != 0 || _height % largest != 0)
        {
            throw new ArgumentException($"Not a YOLOX model: its input is {_width}x{_height}, not a multiple of {largest}.", nameof(network));
        }

        _candidates = CellSizes.Sum(cell => _width / cell * (_height / cell));
        _input = new float[3 * _width * _height];
    }

    /// <summary>How sure the model is that there is at least one person, 0 to 1. The picture must be upright.</summary>
    /// <exception cref="InvalidDataException">The answer is not what a YOLOX model gives.</exception>
    public float Score(RgbImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        Fit(image);
        return Best(_network.Run(_input));
    }

    /// <summary>The surest candidate: how sure it is that there is something, times how sure that it is a person.</summary>
    private float Best(float[] output)
    {
        if (output.Length != _candidates * ValuesPerCandidate)
        {
            throw new InvalidDataException($"Not a YOLOX model: {output.Length} values, not {_candidates} candidates of {ValuesPerCandidate}.");
        }

        var best = 0f;
        for (var at = 0; at < output.Length; at += ValuesPerCandidate)
        {
            best = Math.Max(best, output[at + Objectness] * output[at + Person]);
        }

        // Math.Max lets a NaN through, and NaN compares false with any level: it would pass for an empty room.
        return float.IsFinite(best) ? best : throw new InvalidDataException("The model gave something that is not a number.");
    }

    /// <summary>Fills the input with the picture, enlarged or shrunk (bilinear, rounded) as YOLOX does it.</summary>
    private void Fit(RgbImage image)
    {
        var ratio = Math.Min(_width / (double)image.Width, _height / (double)image.Height);
        // At least a pixel, for a picture so long and thin that it would vanish.
        var width = Math.Max(1, (int)(image.Width * ratio));
        var height = Math.Max(1, (int)(image.Height * ratio));

        var columns = Spots(width, image.Width);
        var rows = Spots(height, image.Height);
        var plane = _width * _height;
        var rowBytes = image.Width * 3;
        Array.Fill(_input, Padding);
        for (var y = 0; y < height; y++)
        {
            var row = rows[y];
            var above = image.Pixels.AsSpan(row.First * rowBytes, rowBytes);
            var below = image.Pixels.AsSpan(row.Second * rowBytes, rowBytes);
            for (var x = 0; x < width; x++)
            {
                var column = columns[x];
                var (left, right) = (column.First * 3, column.Second * 3);
                var to = (y * _width) + x;
                for (var channel = 0; channel < 3; channel++)
                {
                    var top = Mix(above[left + channel], above[right + channel], column.Share);
                    var bottom = Mix(below[left + channel], below[right + channel], column.Share);
                    // The model takes blue first; the picture has red first.
                    _input[((2 - channel) * plane) + to] = MathF.Round(Mix(top, bottom, row.Share));
                }
            }
        }
    }

    /// <summary>For each new pixel along one side, the two old ones it falls between and how much of the second it takes.</summary>
    private static (int First, int Second, float Share)[] Spots(int to, int from)
    {
        var scale = from / (float)to;
        var spots = new (int, int, float)[to];
        for (var i = 0; i < to; i++)
        {
            var at = Math.Clamp(((i + 0.5f) * scale) - 0.5f, 0, from - 1);
            var first = (int)at;
            spots[i] = (first, Math.Min(first + 1, from - 1), at - first);
        }

        return spots;
    }

    private static float Mix(float a, float b, float share) => a + ((b - a) * share);
}
