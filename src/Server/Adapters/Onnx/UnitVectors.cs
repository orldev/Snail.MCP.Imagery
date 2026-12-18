using System.Numerics.Tensors;
using Microsoft.ML.OnnxRuntime;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>The vectors a network answers with, each brought to the length 1.</summary>
internal static class UnitVectors
{
    /// <summary>Asks <paramref name="network"/> about <paramref name="count"/> things at once.</summary>
    /// <param name="network">The ONNX session that looks at pictures or at words.</param>
    /// <param name="input">All it is given.</param>
    /// <param name="output">The name of the answer that has one vector for each thing.</param>
    /// <param name="count">How many things they are.</param>
    public static IReadOnlyList<float[]> Of(InferenceSession network, OrtValue input, string output, int count)
    {
        using RunOptions run = new();
        using IDisposableReadOnlyCollection<OrtValue> outputs = network.Run(run, network.InputNames, [input], [output]);
        ReadOnlySpan<float> answer = outputs[0].GetTensorDataAsSpan<float>();
        int length = answer.Length / count;
        List<float[]> vectors = [];

        for (int start = 0; start < answer.Length; start += length)
            vectors.Add(Evened(answer.Slice(start, length)));

        return vectors;
    }

    private static float[] Evened(ReadOnlySpan<float> answer)
    {
        float[] vector = new float[answer.Length];
        TensorPrimitives.Divide(answer, TensorPrimitives.Norm(answer), vector);

        return vector;
    }
}
