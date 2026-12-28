using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using VigiaHud.Core.People;

namespace VigiaHud.Console;

/// <summary>An ONNX file run by ONNX Runtime on the PC (DECISIONS 029).</summary>
public sealed class OnnxNetwork : INeuralNetwork, IDisposable
{
    private readonly InferenceSession _session;
    private readonly string _input;

    public OnnxNetwork(string path)
    {
        using var options = new SessionOptions { IntraOpNumThreads = 4 };
        _session = new InferenceSession(path, options);
        var input = _session.InputMetadata.First();
        _input = input.Key;
        // One picture, three colours, height, width; a size the file leaves open comes as -1.
        var size = input.Value.Dimensions;
        (InputWidth, InputHeight) = size.Length == 4 ? (size[3], size[2]) : (0, 0);
    }

    public int InputWidth { get; }

    public int InputHeight { get; }

    public float[] Run(float[] input)
    {
        var tensor = new DenseTensor<float>(input, [1, 3, InputHeight, InputWidth]);
        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(_input, tensor)]);
        return results.First().AsEnumerable<float>().ToArray();
    }

    public void Dispose() => _session.Dispose();
}
