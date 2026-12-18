using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Adapters.Mflux;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Tests.Mflux;

/// <summary>The program as the engine starts it, over a script that stands in for mflux.</summary>
public sealed class MfluxEngineTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    private readonly string _pictures;

    public MfluxEngineTests() => _pictures = Directory.CreateDirectory(Path.Combine(_folder.Root, "pictures")).FullName;

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Draw_WithSeveralSeeds_TellsMfluxWhatToDraw()
    {
        MfluxEngine engine = Engine("""printf '%s\n' "$@" > told""");

        await engine.DrawAsync(Task("a lemon", 3, 8), _pictures, CancellationToken.None);

        string[] told = await File.ReadAllLinesAsync(Path.Combine(_pictures, "told"));
        Assert.Equal(
            "--model flux2-klein-4b --quantize 8 --steps 4 --width 640 --height 256 --prompt-file prompt.txt --output drawn.png --no-exif --seed 3 8",
            string.Join(' ', told));
    }

    /// <summary>Words that look like options reach mflux as words: they go in a file, never on its command line.</summary>
    [Fact]
    public async Task Draw_OfWordsThatLookLikeOptions_HandsThemOverAsTheyAre()
    {
        MfluxEngine engine = Engine("""cat prompt.txt > heard""");

        await engine.DrawAsync(Task("--help \"me\"", 3), _pictures, CancellationToken.None);

        Assert.Equal("--help \"me\"", await File.ReadAllTextAsync(Path.Combine(_pictures, "heard")));
    }

    [Fact]
    public async Task Draw_OfAnything_RunsMfluxOfflineOnTheFolderOfTheModels()
    {
        MfluxEngine engine = Engine("""echo "$HF_HUB_OFFLINE $HF_HUB_CACHE" > where""");

        await engine.DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);

        Assert.Equal($"1 {_folder.Models}", (await File.ReadAllTextAsync(Path.Combine(_pictures, "where"))).Trim());
    }

    [Fact]
    public async Task Draw_WithSeveralSeeds_AnswersAFileForEachInTheirOrder()
    {
        DrawingResult drawn = await Engine("true").DrawAsync(Task("a lemon", 3, 8), _pictures, CancellationToken.None);

        Assert.Equal(["drawn_seed_3.png", "drawn_seed_8.png"], drawn.Files.Select(Path.GetFileName));
    }

    [Fact]
    public async Task Draw_WhenMfluxEnds_LeavesNoFileOfTheWords()
    {
        await Engine("true").DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);

        Assert.False(File.Exists(Path.Combine(_pictures, "prompt.txt")));
    }

    [Fact]
    public async Task Draw_WithOneSeed_ExpectsTheNameAsItWasGiven()
    {
        DrawingResult drawn = await Engine("exit 0").DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);

        Assert.Equal(["drawn.png"], drawn.Files.Select(Path.GetFileName));
    }

    [Fact]
    public async Task Draw_WhenMfluxFails_GivesItsLastWords()
    {
        DrawingResult drawn = await Engine("seq 1 5000; echo 'out of memory' >&2; exit 3").DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);

        Assert.Equal(ErrorTypes.Engine, drawn.Failure!.Type);
        Assert.Contains("exit code 3", drawn.Failure.Message, StringComparison.Ordinal);
        Assert.Contains("out of memory", drawn.Failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("| 100 |", drawn.Failure.Message, StringComparison.Ordinal);
    }

    /// <summary>A child that outlives mflux belongs to launchd by then, and holds the memory of a model as long as it lives.</summary>
    [Fact]
    public async Task Draw_WhenMfluxLeavesAChildBehind_StopsIt()
    {
        string child = Path.Combine(_pictures, "child");

        await Engine("sleep 60 & echo $! > child; exit 0").DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);
        int id = int.Parse(await File.ReadAllTextAsync(child), System.Globalization.CultureInfo.InvariantCulture);

        await Eventually.TrueAsync(() => !IsAlive(id));
    }

    [Fact]
    public async Task Draw_Cancelled_StopsWhatMfluxStarted()
    {
        MfluxEngine engine = Engine("sleep 60 & echo $! > child; wait");
        using CancellationTokenSource source = new();
        string child = Path.Combine(_pictures, "child");

        Task<DrawingResult> drawing = engine.DrawAsync(Task("a lemon", 3), _pictures, source.Token);
        await Eventually.TrueAsync(() => File.Exists(child) && new FileInfo(child).Length > 1);
        int id = int.Parse(await File.ReadAllTextAsync(child), System.Globalization.CultureInfo.InvariantCulture);
        await source.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => drawing);
        await Eventually.TrueAsync(() => !IsAlive(id));
    }

    [Fact]
    public async Task Draw_WithoutMflux_SaysWhereItWasLookedFor()
    {
        MfluxEngine engine = Engine();

        DrawingResult drawn = await engine.DrawAsync(Task("a lemon", 3), _pictures, CancellationToken.None);

        Assert.Null(engine.Version);
        Assert.Contains("mflux-generate-flux2", drawn.Failure!.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Version_OfAnInstalledMflux_IsReadBesideItsPrograms()
    {
        Directory.CreateDirectory(_folder.Programs);
        Directory.CreateDirectory(Path.Combine(_folder.Programs, "..", "lib", "python3.12", "site-packages", "mflux-0.24.0.dist-info"));

        Assert.Equal("mflux 0.24.0", Engine().Version);
    }

    /// <summary>Every family of models has a program of its own in mflux.</summary>
    [Fact]
    public async Task Draw_WithAnotherModel_RunsItsProgram()
    {
        _folder.WriteProgram("mflux-generate-z-image-turbo", """echo "$2" > model""");

        DrawingResult drawn = await Engine().DrawAsync(Task("a lemon", 3) with { Model = ServerFolder.ZImage }, _pictures, CancellationToken.None);

        Assert.Null(drawn.Failure);
        Assert.Equal("z-image-turbo", (await File.ReadAllTextAsync(Path.Combine(_pictures, "model"))).Trim());
    }

    /// <summary>mflux does not know the model, so it is told where the weights are and whose they are like.</summary>
    [Fact]
    public async Task Draw_WithAModelMadeFromAnother_TellsMfluxBoth()
    {
        _folder.WriteProgram("mflux-generate-flux2-edit", """printf '%s\n' "$@" > told""");
        KnownModel model = new AddedModel("klein-4bit", "flux2-klein-base-4b", "a/klein-4bit", "r", "MIT", ModelPurpose.Editing, 1).Known()!;

        await Engine().DrawAsync(Task("a lemon", 3) with { Model = model, Photos = ["/p/photo-1.png"] }, _pictures, CancellationToken.None);

        Assert.Equal(
            $"--model {_folder.Models}/models--a--klein-4bit/snapshots/r --base-model flux2-klein-base-4b --quantize 8 --steps 4 --width 640 --height 256 --prompt-file prompt.txt --output drawn.png --no-exif --guidance 4 --image-paths /p/photo-1.png --seed 3",
            string.Join(' ', await File.ReadAllLinesAsync(Path.Combine(_pictures, "told"))));
    }

    /// <summary>Without its adapter and its guidance the model would draw mud in eight steps.</summary>
    [Fact]
    public async Task Draw_FromPhotos_GivesMfluxThePhotosAndTheAdapter()
    {
        _folder.WriteProgram("mflux-generate-qwen-edit", """printf '%s\n' "$@" > told""");
        DrawingInstructions task = new("a car", ServerFolder.Qwen, 1184, 880, 8, [3]) { Photos = ["/p/photo-1.png", "/p/photo-2.png"] };

        await Engine().DrawAsync(task, _pictures, CancellationToken.None);

        string adapter = Path.Combine(
            _folder.Models,
            "models--lightx2v--Qwen-Image-Edit-2511-Lightning/snapshots/107d238d68b8387e32843d0b4a2e24ceb0d3ad86/Qwen-Image-Edit-2511-Lightning-8steps-V1.0-bf16.safetensors");
        Assert.Equal(
            $"--model qwen-image-edit-2511 --quantize 8 --steps 8 --width 1184 --height 880 --prompt-file prompt.txt --output drawn.png --no-exif --guidance 1 --lora {adapter} 1.0 --image-paths /p/photo-1.png /p/photo-2.png --seed 3",
            string.Join(' ', await File.ReadAllLinesAsync(Path.Combine(_pictures, "told"))));
    }

    /// <summary>Without --low-ram mflux takes 53 GB for what needs 10.</summary>
    [Fact]
    public async Task Enlarge_APicture_TellsMfluxItsSideAndSparesTheMemory()
    {
        _folder.WriteProgram("mflux-upscale-seedvr2", """printf '%s\n' "$@" > told; echo "$HF_HUB_OFFLINE $HF_HUB_CACHE" > where""");

        EnlargementResult enlarged = await Engine().EnlargeAsync(new EnlargementInstructions("/p/small.png", ServerFolder.SeedVr, 1500, 1), _pictures, CancellationToken.None);

        Assert.Equal(
            "--model seedvr2-3b --image-path /p/small.png --resolution 1500 --output larger.png --no-exif --low-ram --seed 1",
            string.Join(' ', await File.ReadAllLinesAsync(Path.Combine(_pictures, "told"))));
        Assert.Equal($"1 {_folder.Models}", (await File.ReadAllTextAsync(Path.Combine(_pictures, "where"))).Trim());
        Assert.Equal(Path.Combine(_pictures, "larger.png"), enlarged.File);
    }

    [Fact]
    public async Task Enlarge_WhenMfluxFails_GivesItsLastWords()
    {
        _folder.WriteProgram("mflux-upscale-seedvr2", "echo 'out of memory' >&2; exit 3");

        EnlargementResult enlarged = await Engine().EnlargeAsync(new EnlargementInstructions("/p/small.png", ServerFolder.SeedVr, 1500, 1), _pictures, CancellationToken.None);

        Assert.Null(enlarged.File);
        Assert.Contains("out of memory", enlarged.Failure!.Message, StringComparison.Ordinal);
    }

    private static DrawingInstructions Task(string prompt, params int[] seeds) => new(prompt, ServerFolder.Flux, 640, 256, 4, seeds);

    private static bool IsAlive(int id)
    {
        try
        {
            using System.Diagnostics.Process process = System.Diagnostics.Process.GetProcessById(id);

            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private MfluxEngine Engine(string script)
    {
        _folder.WriteProgram(MfluxPresets.Of(ServerFolder.Flux)!.Program, script);

        return Engine();
    }

    private MfluxEngine Engine()
    {
        IOptions<ServerSettings> settings = Options.Create(new ServerSettings { ProgramsFolder = _folder.Programs, ModelsFolder = _folder.Models });

        return new MfluxEngine(settings, new ModelStorage(settings));
    }
}
