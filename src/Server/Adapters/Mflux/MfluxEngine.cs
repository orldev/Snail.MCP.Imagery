using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Adapters.Programs;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Mflux;

/// <summary>mflux, the MLX port of FLUX: a process of its own per piece of work, so its memory is given back when it ends.</summary>
/// <remarks>
/// The prompt goes through a file: an argument shows in the list of processes to everybody on the Mac, and one that
/// begins with a dash reads as an option. The hub is offline, so a drawing never begins a download of its own.
/// </remarks>
internal sealed class MfluxEngine(IOptions<ServerSettings> settings, ModelStorage storage) : IDrawingEngine, IEnlargementEngine
{
    private const string PromptFile = "prompt.txt";

    private const string PictureName = "drawn";

    private const string EnlargingProgram = "mflux-upscale-seedvr2";

    private const string LargerPicture = "larger.png";

    private readonly string _programs = ServerSettings.Resolved(settings.Value.ProgramsFolder);

    /// <inheritdoc/>
    public string? Version => InstalledVersion() is { } version ? $"mflux {version}" : null;

    /// <inheritdoc/>
    public async Task<DrawingResult> DrawAsync(DrawingInstructions task, string folder, CancellationToken cancellationToken)
    {
        MfluxPresets presets = MfluxPresets.Of(task.Model) ?? throw new InvalidOperationException($"The model '{task.Model.Name}' does not draw.");
        string prompt = Path.Combine(folder, PromptFile);
        await File.WriteAllTextAsync(prompt, task.Prompt, cancellationToken);

        try
        {
            ImageryRefusal? failure = await RunAsync(presets.Program, ArgumentsOf(presets, task), folder, cancellationToken);

            return failure is null
                ? new DrawingResult([.. task.Seeds.Select(seed => Path.Combine(folder, FileOf(seed, task.Seeds.Count)))])
                : new DrawingResult([], failure);
        }
        finally
        {
            File.Delete(prompt);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// With --low-ram: without it mflux keeps every buffer it ever used, 53 GB for a picture that needs 10, and is no
    /// faster. The side is given in pixels: the form "2x" rounds it to 16 and changes the shape.
    /// </remarks>
    public async Task<EnlargementResult> EnlargeAsync(EnlargementInstructions task, string folder, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> arguments =
        [
            "--model", task.Model.Name,
            "--image-path", task.Picture,
            "--resolution", Text(task.ShortSide),
            "--output", LargerPicture,
            "--no-exif",
            "--low-ram",
            "--seed", Text(task.Seed)
        ];
        ImageryRefusal? failure = await RunAsync(EnlargingProgram, arguments, folder, cancellationToken);

        return failure is null ? new EnlargementResult(Path.Combine(folder, LargerPicture)) : new EnlargementResult(null, failure);
    }

    /// <summary>Runs one of mflux's programs in <paramref name="folder"/>; null when it did its work, or why it did not.</summary>
    private async Task<ImageryRefusal?> RunAsync(string name, IReadOnlyList<string> arguments, string folder, CancellationToken cancellationToken)
    {
        string program = Path.Combine(_programs, name);

        if (!File.Exists(program))
            return new ImageryRefusal($"The program of the model is not at {program}.", $"Install mflux on the server, or set '{ServerSettings.SectionName}:{nameof(ServerSettings.ProgramsFolder)}'.", RefusalTypes.Engine);

        ProcessStartInfo start = ProgramRun.StartOf(program, arguments);

        start.WorkingDirectory = folder;
        start.Environment["HF_HUB_CACHE"] = storage.Folder;
        start.Environment["HF_HUB_OFFLINE"] = "1";
        ProgramEnd end = await ProgramRun.RunAsync(start, cancellationToken);

        return end.ExitCode == 0 ? null : new ImageryRefusal($"mflux ended with the exit code {end.ExitCode}: {end.LastWords}", null, RefusalTypes.Engine);
    }

    private IReadOnlyList<string> ArgumentsOf(MfluxPresets presets, DrawingInstructions task) =>
    [
        .. ModelOf(task.Model),
        "--quantize", Text(presets.Bits),
        "--steps", Text(task.Steps),
        "--width", Text(task.Width),
        "--height", Text(task.Height),
        "--prompt-file", PromptFile,
        "--output", $"{PictureName}.png",
        "--no-exif",
        .. GuidanceOf(presets),
        .. AdapterOf(task.Model),
        .. PhotosOf(task),
        "--seed", .. task.Seeds.Select(Text)
    ];

    /// <remarks>
    /// A model mflux does not know goes as a folder: it would look for the newest revision of the repository, and only the one the
    /// model was added at is on the disk.
    /// </remarks>
    private IReadOnlyList<string> ModelOf(KnownModel model) =>
        model.Family is { } family ? ["--model", storage.FolderOf(model), "--base-model", family] : ["--model", model.Name];

    private static IReadOnlyList<string> GuidanceOf(MfluxPresets presets) => presets.Guidance is { } guidance ? ["--guidance", Text(guidance)] : [];

    private IReadOnlyList<string> AdapterOf(KnownModel model) => storage.AdapterOf(model) is { } adapter ? ["--lora", adapter, "1.0"] : [];

    private static IReadOnlyList<string> PhotosOf(DrawingInstructions task) => task.Photos.Count > 0 ? ["--image-paths", .. task.Photos] : [];

    /// <remarks>mflux names the file as it is told for one seed, and adds the seed to the name for several.</remarks>
    private static string FileOf(int seed, int count) => count == 1 ? $"{PictureName}.png" : $"{PictureName}_seed_{Text(seed)}.png";

    /// <remarks>Read from the folder of the installed package beside the programs: asking mflux itself starts Python for seconds.</remarks>
    private string? InstalledVersion()
    {
        DirectoryInfo libraries = new(Path.Combine(_programs, "..", "lib"));

        if (!libraries.Exists)
            return null;

        IEnumerable<DirectoryInfo> packages = libraries.EnumerateDirectories("python*")
            .Select(python => new DirectoryInfo(Path.Combine(python.FullName, "site-packages")))
            .Where(folder => folder.Exists);
        DirectoryInfo? package = packages.SelectMany(folder => folder.EnumerateDirectories("mflux-*.dist-info")).FirstOrDefault();

        return package?.Name["mflux-".Length..^".dist-info".Length];
    }

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
