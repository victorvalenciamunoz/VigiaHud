namespace VigiaHud.Core.People;

/// <summary>
/// A trained network loaded and ready: numbers in, numbers out. Behind an interface so that Core does not depend on the
/// engine that runs it (ONNX Runtime, DECISIONS 029 and 031) and the detector is tested with a fake.
/// </summary>
public interface INeuralNetwork
{
    /// <summary>The width of the picture it takes, in pixels.</summary>
    int InputWidth { get; }

    /// <summary>The height of the picture it takes, in pixels.</summary>
    int InputHeight { get; }

    /// <summary>
    /// Runs it once. <paramref name="input"/> is one picture as three planes, one per colour, each row after row; it is
    /// only valid during the call. Returns the first output, flat, valid until the next call.
    /// </summary>
    float[] Run(float[] input);
}
