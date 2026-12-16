using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.ML.OnnxRuntime;
using SkiaSharp;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>One more thing this program does: run as "embed folder" or "embed-text folder", it turns what the folder names into vectors and ends.</summary>
internal static class EmbeddingProgram
{
    /// <summary>The first argument that makes the program do so with pictures instead of serve.</summary>
    public const string Command = "embed";

    /// <summary>The first argument that makes the program do so with words.</summary>
    public const string TextCommand = "embed-text";

    /// <summary>The file in <paramref name="folder"/> that names the pictures or has the words.</summary>
    public static string TaskIn(string folder) => Path.Combine(folder, "task.json");

    /// <summary>The file in <paramref name="folder"/> the vectors are written to.</summary>
    public static string EmbeddingsIn(string folder) => Path.Combine(folder, "embeddings.json");

    /// <summary>Writes a vector or a refusal for every picture; the exit code is 0, or 1 with the reason in the error stream.</summary>
    public static int Run(string folder) => Run(folder, ServerJson.Default.EmbeddingInstructions, Embedded);

    /// <summary>Writes a vector for every text; the exit code is as that of <see cref="Run(string)"/>.</summary>
    public static int RunText(string folder) => Run(folder, ServerJson.Default.TextEmbeddingInstructions, Embedded);

    private static int Run<TTask>(string folder, JsonTypeInfo<TTask> shape, Func<TTask, IReadOnlyList<Embedding>> embed)
    {
        try
        {
            TTask task = JsonSerializer.Deserialize(File.ReadAllBytes(TaskIn(folder)), shape)!;
            File.WriteAllBytes(EmbeddingsIn(folder), JsonSerializer.SerializeToUtf8Bytes(embed(task), ServerJson.Default.IReadOnlyListEmbedding));

            return 0;
        }
        catch (Exception failure) when (failure is OnnxRuntimeException or IOException or JsonException or InvalidOperationException)
        {
            Console.Error.WriteLine(failure.Message);

            return 1;
        }
    }

    private static IReadOnlyList<Embedding> Embedded(EmbeddingInstructions task)
    {
        List<(int Number, float[] Colours)> seen = [];
        List<Embedding> damaged = [];

        foreach (NumberedPicture picture in task.Pictures)
        {
            if (ColoursOf(picture.File) is { } colours)
                seen.Add((picture.Number, colours));
            else
                damaged.Add(new Embedding { Number = picture.Number, Failure = Refusals.Damaged });
        }

        if (seen.Count == 0)
            return damaged;

        IReadOnlyList<float[]> vectors = PictureNetwork.Embed(task.Network, [.. seen.Select(picture => picture.Colours)]);

        return [.. seen.Zip(vectors, (picture, vector) => new Embedding { Number = picture.Number, Vector = vector }), .. damaged];
    }

    private static IReadOnlyList<Embedding> Embedded(TextEmbeddingInstructions task)
    {
        IReadOnlyList<float[]> vectors = TextNetwork.Embed(task.Network, TextTokens.Of(task.Vocabulary, task.Texts));

        return [.. vectors.Select((vector, index) => new Embedding { Number = index + 1, Vector = vector })];
    }

    private static float[]? ColoursOf(string file)
    {
        using SKBitmap? picture = UprightPicture.Read(file);

        return picture is null ? null : PictureNetwork.ColoursOf(picture);
    }
}
