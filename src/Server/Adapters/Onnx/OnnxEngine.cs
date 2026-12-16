using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.ML.OnnxRuntime;
using Snail.Imagery.Server.Adapters.Programs;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>ONNX Runtime in a process of its own per cutout and per batch of embeddings: this very program, told what to do.</summary>
/// <remarks>
/// A network takes up to 14 GB for the seconds it works, and after it is closed the process that ran it keeps 1.4 to 4
/// (16.12.2026). A process of its own gives all of it back, stops at once, and takes nothing down when it breaks.
/// </remarks>
internal sealed class OnnxEngine : ICutoutEngine, IEmbeddingEngine
{
    private const string Assembly = "snail-imagery-server.dll";

    /// <inheritdoc/>
    public string Version { get; } = $"ONNX Runtime {typeof(InferenceSession).Assembly.GetName().Version?.ToString(3)}";

    /// <inheritdoc/>
    public async Task<CutPieces> CutAsync(CutoutInstructions task, string folder, CancellationToken cancellationToken)
    {
        string told = CuttingProgram.TaskIn(folder);
        await File.WriteAllBytesAsync(told, JsonSerializer.SerializeToUtf8Bytes(task, ServerJson.Default.CutoutInstructions), cancellationToken);
        ProgramEnd end = await RunAsync(CuttingProgram.Command, folder, cancellationToken);

        File.Delete(told);

        if (end.ExitCode != 0)
            return new CutPieces([], new ImageryRefusal($"Cutting ended with the exit code {end.ExitCode}: {end.LastWords}", null, RefusalTypes.Engine));

        await using FileStream said = File.OpenRead(CuttingProgram.SilhouettesIn(folder));
        IReadOnlyList<Silhouette> silhouettes = (await JsonSerializer.DeserializeAsync(said, ServerJson.Default.IReadOnlyListSilhouette, cancellationToken))!;

        return new CutPieces(silhouettes);
    }

    /// <inheritdoc/>
    public Task<EmbeddedBatch> EmbedAsync(EmbeddingInstructions task, CancellationToken cancellationToken) =>
        EmbedAsync(EmbeddingProgram.Command, task, ServerJson.Default.EmbeddingInstructions, cancellationToken);

    /// <inheritdoc/>
    public Task<EmbeddedBatch> EmbedTextAsync(TextInstructions task, CancellationToken cancellationToken) =>
        EmbedAsync(EmbeddingProgram.TextCommand, task, ServerJson.Default.TextInstructions, cancellationToken);

    private static async Task<EmbeddedBatch> EmbedAsync<TTask>(string command, TTask task, JsonTypeInfo<TTask> shape, CancellationToken cancellationToken)
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory("imagery-embeddings-");

        try
        {
            await File.WriteAllBytesAsync(EmbeddingProgram.TaskIn(folder.FullName), JsonSerializer.SerializeToUtf8Bytes(task, shape), cancellationToken);
            ProgramEnd end = await RunAsync(command, folder.FullName, cancellationToken);

            if (end.ExitCode != 0)
                return new EmbeddedBatch([], new ImageryRefusal($"Making the vectors ended with the exit code {end.ExitCode}: {end.LastWords}", null, RefusalTypes.Engine));

            await using FileStream said = File.OpenRead(EmbeddingProgram.EmbeddingsIn(folder.FullName));
            IReadOnlyList<Embedding> embeddings = (await JsonSerializer.DeserializeAsync(said, ServerJson.Default.IReadOnlyListEmbedding, cancellationToken))!;

            return new EmbeddedBatch(embeddings);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    private static Task<ProgramEnd> RunAsync(string command, string folder, CancellationToken cancellationToken)
    {
        (string program, IReadOnlyList<string> itself) = Program();

        return ProgramRun.RunAsync(ProgramRun.StartOf(program, [.. itself, command, folder]), cancellationToken);
    }

    /// <remarks>The published program is one file. Built and not published it is an assembly beside whatever hosts it, which dotnet runs.</remarks>
    private static (string Program, IReadOnlyList<string> Arguments) Program()
    {
        string assembly = Path.Combine(AppContext.BaseDirectory, Assembly);

        return File.Exists(assembly) ? ("dotnet", [assembly]) : (Environment.ProcessPath!, []);
    }
}
