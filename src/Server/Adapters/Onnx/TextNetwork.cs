using Microsoft.ML.OnnxRuntime;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>The half of SigLIP 2 that reads words: a text gets a vector close to those of the pictures it describes.</summary>
internal static class TextNetwork
{
    /// <summary>The one vector for the whole text; the other output has one for every piece of it.</summary>
    private const string WholeText = "pooler_output";

    /// <summary>A vector of length 1 for each text, given as its <see cref="TextPieces"/>, in their order.</summary>
    public static IReadOnlyList<float[]> Embed(string file, IReadOnlyList<long[]> texts)
    {
        using InferenceSession network = Networks.Open(file);
        using OrtValue input = OrtValue.CreateTensorValueFromMemory<long>([.. texts.SelectMany(pieces => pieces)], [texts.Count, TextPieces.Count]);

        return UnitVectors.Of(network, input, WholeText, texts.Count);
    }
}
