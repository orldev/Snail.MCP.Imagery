using Microsoft.ML.OnnxRuntime;
using SessionOptions = Microsoft.ML.OnnxRuntime.SessionOptions;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>Opens the files of networks and hands them numbers.</summary>
internal static class Networks
{
    /// <summary>Opens a network to run on the processor.</summary>
    /// <remarks>
    /// The processor and not the graphics chip: CoreML was still compiling BiRefNet after four minutes, and the processor
    /// is done in four seconds. Without the memory pattern the same network takes 11 GB instead of 15 (16.12.2026).
    /// </remarks>
    public static InferenceSession Open(string file)
    {
        using SessionOptions settings = new() { EnableCpuMemArena = false, EnableMemoryPattern = false };

        return new InferenceSession(file, settings);
    }

    /// <summary>Numbers in the shape a network takes.</summary>
    public static OrtValue Tensor(float[] values, params long[] shape) => OrtValue.CreateTensorValueFromMemory(values, shape);
}
