using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;

namespace VigiaHud.Console;

/// <summary>
/// A person model tried on the PC (DECISIONS 029): an ONNX file that takes a picture and gives how sure it is that
/// there is somebody in it, from 0 to 1. Two families, told apart by their output: YOLOX (picture fitted into the
/// input, rest grey, colours blue first, 0 to 255) and D-FINE (picture stretched to the input, red first, 0 to 1).
/// Where the person is does not matter for an alarm, so the boxes are not read.
/// </summary>
public sealed class PersonModel : IDisposable
{
    /// <summary>In the 80 kinds of thing of COCO, which both families know, a person is the first.</summary>
    private const int Person = 0;

    /// <summary>YOLOX: each candidate is a box (4), whether there is anything (1) and the 80 kinds.</summary>
    private const int YoloxObjectness = 4;
    private const int YoloxValues = 85;

    private const byte YoloxPadding = 114;

    private readonly InferenceSession _session;
    private readonly string _input;
    private readonly bool _isDfine;
    private readonly int _width;
    private readonly int _height;

    public PersonModel(string path)
    {
        using var options = new SessionOptions { IntraOpNumThreads = 4 };
        _session = new InferenceSession(path, options);
        _isDfine = _session.OutputMetadata.ContainsKey("logits");
        var input = _session.InputMetadata.First();
        _input = input.Key;
        // D-FINE takes any size, but was trained on this one; YOLOX says its own.
        var size = input.Value.Dimensions;
        (_width, _height) = _isDfine ? (640, 640) : (size[3], size[2]);
    }

    /// <summary>How sure the model is that there is at least one person, 0 to 1.</summary>
    public float Score(ColorImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var tensor = new DenseTensor<float>(_isDfine ? Stretch(image) : Fit(image), [1, 3, _height, _width]);
        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_input, tensor)]);
        return _isDfine
            ? BestDfine(results.First(r => r.Name == "logits").AsTensor<float>())
            : BestYolox(results.First().AsTensor<float>());
    }

    public void Dispose() => _session.Dispose();

    private static float BestDfine(Tensor<float> logits)
    {
        var best = float.MinValue;
        for (var i = 0; i < logits.Dimensions[1]; i++)
        {
            best = Math.Max(best, logits[0, i, Person]);
        }

        return 1 / (1 + MathF.Exp(-best));
    }

    private static float BestYolox(Tensor<float> candidates)
    {
        if (candidates.Dimensions[2] != YoloxValues)
        {
            throw new InvalidDataException($"Not a YOLOX model: {candidates.Dimensions[2]} values per candidate.");
        }

        var best = 0f;
        for (var i = 0; i < candidates.Dimensions[1]; i++)
        {
            best = Math.Max(best, candidates[0, i, YoloxObjectness] * candidates[0, i, YoloxObjectness + 1 + Person]);
        }

        return best;
    }

    private float[] Stretch(ColorImage image)
    {
        var values = new float[3 * _width * _height];
        Resize(image, _width, _height, (x, y, channel, value) => values[(((channel * _height) + y) * _width) + x] = value / 255f);
        return values;
    }

    private float[] Fit(ColorImage image)
    {
        var values = new float[3 * _width * _height];
        Array.Fill(values, YoloxPadding);
        var ratio = Math.Min(_width / (double)image.Width, _height / (double)image.Height);
        Resize(image, (int)(image.Width * ratio), (int)(image.Height * ratio),
            (x, y, channel, value) => values[((((2 - channel) * _height) + y) * _width) + x] = MathF.Round(value));
        return values;
    }

    /// <summary>Bilinear, as both projects do it.</summary>
    private static void Resize(ColorImage image, int width, int height, Action<int, int, int, float> set)
    {
        var (scaleX, scaleY) = (image.Width / (float)width, image.Height / (float)height);
        for (var y = 0; y < height; y++)
        {
            var fromY = Math.Clamp(((y + 0.5f) * scaleY) - 0.5f, 0, image.Height - 1);
            var top = (int)fromY;
            var bottom = Math.Min(top + 1, image.Height - 1);
            for (var x = 0; x < width; x++)
            {
                var fromX = Math.Clamp(((x + 0.5f) * scaleX) - 0.5f, 0, image.Width - 1);
                var left = (int)fromX;
                var right = Math.Min(left + 1, image.Width - 1);
                for (var channel = 0; channel < 3; channel++)
                {
                    var above = Mix(At(left, top), At(right, top), fromX - left);
                    var below = Mix(At(left, bottom), At(right, bottom), fromX - left);
                    set(x, y, channel, Mix(above, below, fromY - top));

                    float At(int column, int row) => image.Rgb[(((row * image.Width) + column) * 3) + channel];
                }
            }
        }
    }

    private static float Mix(float a, float b, float share) => a + ((b - a) * share);
}
