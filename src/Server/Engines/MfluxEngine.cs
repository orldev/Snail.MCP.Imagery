using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Programs;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Engines;

/// <summary>mflux, the MLX port of FLUX: a process of its own per drawing, so its memory is given back when it ends.</summary>
/// <remarks>
/// The prompt goes through a file: an argument shows in the list of processes to everybody on the Mac, and one that
/// begins with a dash reads as an option. The hub is offline, so a drawing never begins a download of its own.
/// </remarks>
internal sealed class MfluxEngine(IOptions<ServerSettings> settings, ModelShelf shelf) : IPaintEngine
{
    private const string PromptFile = "prompt.txt";

    private const string PictureName = "drawn";

    private readonly string _programs = ServerSettings.Resolved(settings.Value.ProgramsFolder);

    /// <inheritdoc/>
    public string? Version => InstalledVersion() is { } version ? $"mflux {version}" : null;

    /// <inheritdoc/>
    public async Task<Painted> PaintAsync(PaintTask task, string folder, CancellationToken cancellationToken)
    {
        DrawingHabits habits = task.Model.Drawing ?? throw new InvalidOperationException($"The model '{task.Model.Name}' does not draw.");
        string program = Path.Combine(_programs, habits.Program);

        if (!File.Exists(program))
            return Failed($"The program that draws is not at {program}.", $"Install mflux on the server, or set '{ServerSettings.SectionName}:{nameof(ServerSettings.ProgramsFolder)}'.");

        string prompt = Path.Combine(folder, PromptFile);
        await File.WriteAllTextAsync(prompt, task.Prompt, cancellationToken);

        try
        {
            ProgramEnd end = await ProgramRun.RunAsync(StartOf(program, habits, task, folder), cancellationToken);

            return end.ExitCode == 0
                ? new Painted([.. task.Seeds.Select(seed => Path.Combine(folder, FileOf(seed, task.Seeds.Count)))])
                : Failed($"mflux ended with the exit code {end.ExitCode}: {end.LastWords}", null);
        }
        finally
        {
            File.Delete(prompt);
        }
    }

    private ProcessStartInfo StartOf(string program, DrawingHabits habits, PaintTask task, string folder)
    {
        IReadOnlyList<string> arguments =
        [
            "--model", task.Model.Name,
            "--quantize", Text(habits.Bits),
            "--steps", Text(task.Steps),
            "--width", Text(task.Width),
            "--height", Text(task.Height),
            "--prompt-file", PromptFile,
            "--output", $"{PictureName}.png",
            "--no-exif",
            .. GuidanceOf(habits),
            .. AdapterOf(task.Model),
            .. PhotosOf(task),
            "--seed", .. task.Seeds.Select(Text)
        ];

        ProcessStartInfo start = ProgramRun.StartOf(program, arguments);

        start.WorkingDirectory = folder;
        start.Environment["HF_HUB_CACHE"] = shelf.Folder;
        start.Environment["HF_HUB_OFFLINE"] = "1";

        return start;
    }

    private static IReadOnlyList<string> GuidanceOf(DrawingHabits habits) => habits.Guidance is { } guidance ? ["--guidance", Text(guidance)] : [];

    private IReadOnlyList<string> AdapterOf(KnownModel model) => shelf.AdapterOf(model) is { } adapter ? ["--lora", adapter, "1.0"] : [];

    private static IReadOnlyList<string> PhotosOf(PaintTask task) => task.Photos.Count > 0 ? ["--image-paths", .. task.Photos] : [];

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

    private static Painted Failed(string error, string? hint) => new([], new ImageryRefusal(error, hint, RefusalTypes.Engine));

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);
}
