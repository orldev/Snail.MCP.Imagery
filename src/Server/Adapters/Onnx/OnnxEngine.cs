using System.Text.Json;
using Microsoft.ML.OnnxRuntime;
using Snail.Imagery.Server.Adapters.Programs;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Adapters.Onnx;

/// <summary>ONNX Runtime in a process of its own per cutout: this very program, told to cut.</summary>
/// <remarks>
/// A network takes up to 14 GB for the seconds it works, and after it is closed the process that ran it keeps 1.4 to 4
/// (16.12.2026). A process of its own gives all of it back, stops at once, and takes nothing down when it breaks.
/// </remarks>
internal sealed class OnnxEngine : ICutoutEngine
{
    private const string Assembly = "snail-imagery-server.dll";

    /// <inheritdoc/>
    public string Version { get; } = $"ONNX Runtime {typeof(InferenceSession).Assembly.GetName().Version?.ToString(3)}";

    /// <inheritdoc/>
    public async Task<CutPieces> CutAsync(CutoutInstructions task, string folder, CancellationToken cancellationToken)
    {
        string told = CuttingProgram.TaskIn(folder);
        await File.WriteAllBytesAsync(told, JsonSerializer.SerializeToUtf8Bytes(task, ServerJson.Default.CutoutInstructions), cancellationToken);
        (string program, IReadOnlyList<string> itself) = Program();
        ProgramEnd end = await ProgramRun.RunAsync(ProgramRun.StartOf(program, [.. itself, CuttingProgram.Command, folder]), cancellationToken);

        File.Delete(told);

        if (end.ExitCode != 0)
            return new CutPieces([], new ImageryRefusal($"Cutting ended with the exit code {end.ExitCode}: {end.LastWords}", null, RefusalTypes.Engine));

        await using FileStream said = File.OpenRead(CuttingProgram.SilhouettesIn(folder));
        IReadOnlyList<Silhouette> silhouettes = (await JsonSerializer.DeserializeAsync(said, ServerJson.Default.IReadOnlyListSilhouette, cancellationToken))!;

        return new CutPieces(silhouettes);
    }

    /// <remarks>The published program is one file. Built and not published it is an assembly beside whatever hosts it, which dotnet runs.</remarks>
    private static (string Program, IReadOnlyList<string> Arguments) Program()
    {
        string assembly = Path.Combine(AppContext.BaseDirectory, Assembly);

        return File.Exists(assembly) ? ("dotnet", [assembly]) : (Environment.ProcessPath!, []);
    }
}
