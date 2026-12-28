using Microsoft.ML.OnnxRuntime;
using VigiaHud.Core.People;

namespace VigiaHud.Onnx;

/// <summary>
/// An ONNX file run by ONNX Runtime (DECISIONS 029 and 032). One file compiled into both the console and the app, so
/// that the judge on the PC and the phone run the model the same way, and Core stays without packages.
/// </summary>
public sealed class OnnxNetwork : INeuralNetwork, IDisposable
{
    private readonly InferenceSession _session;
    private readonly RunOptions _runOptions = new();
    private readonly string[] _inputs;
    private readonly string[] _outputs;
    private float[] _output = [];

    /// <param name="path">The <c>.onnx</c> file.</param>
    /// <param name="threads">How many threads share the work, the caller's included.</param>
    public OnnxNetwork(string path, int threads)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threads, 1);
        // This version only has Windows' own event tracing; off all the same: nothing of the watch is anybody's business.
        OrtEnv.Instance().DisableTelemetryEvents();
        using var options = new SessionOptions { IntraOpNumThreads = threads, InterOpNumThreads = 1 };
        // Idle threads sleep instead of spinning: a little slower, and no battery burnt between two pieces of work.
        options.AddSessionConfigEntry("session.intra_op.allow_spinning", "0");
        _session = new InferenceSession(path, options);
        var input = _session.InputMetadata.First();
        _inputs = [input.Key];
        _outputs = [_session.OutputMetadata.Keys.First()];
        // One picture, three colours, height, width; a size the file leaves open comes as -1.
        var size = input.Value.Dimensions;
        (InputWidth, InputHeight) = size.Length == 4 ? (size[3], size[2]) : (0, 0);
    }

    public int InputWidth { get; }

    public int InputHeight { get; }

    public float[] Run(float[] input)
    {
        using var tensor = OrtValue.CreateTensorValueFromMemory(input, [1, 3, InputHeight, InputWidth]);
        using var results = _session.Run(_runOptions, _inputs, [tensor], _outputs);
        var answer = results[0].GetTensorDataAsSpan<float>();
        if (_output.Length != answer.Length)
        {
            _output = new float[answer.Length];
        }

        answer.CopyTo(_output);
        return _output;
    }

    public void Dispose()
    {
        _session.Dispose();
        _runOptions.Dispose();
    }
}
