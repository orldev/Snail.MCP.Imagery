using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using ModelContextProtocol.Client;
using SkiaSharp;
using Snail.Imagery.Testing;
using Snail.Sdk.Mcp.Testing;

namespace Snail.MCP.Imagery.Tests;

/// <summary>The Imagery server as a program on a free port, over a folder of its own and scripts that stand in for mflux and hf.</summary>
/// <remarks>The program beside the tests, or the native one <see cref="Variable"/> names.</remarks>
public sealed class ImageryServerProgram : IAsyncLifetime
{
    public const string Key = "testKey1";

    /// <summary>The key of a client that may only draw.</summary>
    public const string DrawingKey = "testKey2";

    /// <summary>The variable that names a published server to test instead of the build beside the tests.</summary>
    private const string Variable = "SNAIL_IMAGERY_HTTP_SERVER";

    /// <summary>The size of the weights somebody/elses, which lie in the cache and are of no model the server knows.</summary>
    public const long UnlistedBytes = 5_000_000;

    private const string Assembly = "snail-imagery-server";

    /// <summary>The server under test, and the variable that names a published one to test instead of the build beside the tests.</summary>
    private const string AskedAssembly = "Snail.MCP.Imagery";

    private const string AskedVariable = "SNAIL_IMAGERY_SERVER";

    /// <summary>The smallest picture the server takes back as a photo: the script writes it for every seed, whatever it was told to draw.</summary>
    private const string Swatch = "iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAIAAACQkWg2AAAAFklEQVR42mM4EWBDEmIY1TCqYfhqAABNl1QQCkyLAQAAAABJRU5ErkJggg==";

    /// <summary>mflux: it names its files the way mflux does, and a prompt of "fail", "slow" or "endless" makes it fail, take its time or never end.</summary>
    private const string Drawing =
        $$"""
        #!/bin/sh
        case "$(cat prompt.txt)" in
          fail) echo "out of memory" >&2; exit 3 ;;
          slow) sleep 3 ;;
          endless) sleep 600 ;;
        esac
        while [ "$1" != "--seed" ]; do shift; done
        shift
        if [ $# -eq 1 ]; then echo {{Swatch}} | base64 -d > drawn.png; exit 0; fi
        for seed in "$@"; do echo {{Swatch}} | base64 -d > "drawn_seed_$seed.png"; done
        """;

    /// <summary>mflux again, which writes the larger picture where it always is.</summary>
    private const string Enlarging =
        $$"""
        #!/bin/sh
        echo {{Swatch}} | base64 -d > larger.png
        """;

    /// <summary>hf: "download repository --revision revision …" brings the weights of Z-Image Turbo, "cache rm model/repository …" takes a model away.</summary>
    private const string Downloading =
        """
        #!/bin/sh
        set -e
        if [ "$1" = "cache" ]; then
          rm -r "$HF_HUB_CACHE/models--$(echo "${3#model/}" | sed 's#/#--#')"
          exit 0
        fi
        folder="$HF_HUB_CACHE/models--$(echo "$2" | sed 's#/#--#')/snapshots/$4/transformer"
        mkdir -p "$folder"
        dd if=/dev/zero of="$folder/model.safetensors" bs=1 count=0 seek=32848304893 2>/dev/null
        """;

    private readonly string _root = TestFolder.Create();

    private Process? _process;

    public string Address { get; } = $"http://127.0.0.1:{Ports.Free()}";

    public string Pictures => Path.Combine(_root, "saved");

    public async Task InitializeAsync()
    {
        InstallModel("models--black-forest-labs--FLUX.2-klein-4B", "e7b7dc27f91deacad38e78976d1f2b499d76a294", 15_980_130_813);
        InstallEditing();
        InstallEnlarging();
        InstallEmbedding();
        InstallNetworks();
        WriteUnlisted();
        WriteProgram("mflux-generate-flux2", Drawing);
        WriteProgram("mflux-generate-qwen-edit", Drawing);
        WriteProgram("mflux-upscale-seedvr2", Enlarging);
        WriteProgram("hf", Downloading);
        _process = Process.Start(StartOfServer())!;
        using HttpClient http = new();
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(60));

        while (!await IsHealthyAsync(http, limit.Token))
            await Task.Delay(100, limit.Token);
    }

    public async Task DisposeAsync()
    {
        _process!.Kill(entireProcessTree: true);
        await _process.WaitForExitAsync();
        _process.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>The tools as a program of their own, told of this server and a key of it.</summary>
    public Task<McpClient> ConnectedAsync(string key = Key) =>
        ServerProgram.StartAsync(AskedAssembly, AskedVariable, new Dictionary<string, string?> { ["SNAIL_MCP_IMAGERY_ADDRESS"] = Address, ["SNAIL_MCP_IMAGERY_API_KEY"] = key });

    /// <summary>The tools as a program of their own, told of no server.</summary>
    public static Task<McpClient> UnconnectedAsync() => ServerProgram.StartAsync(AskedAssembly, AskedVariable);

    private ProcessStartInfo StartOfServer()
    {
        string? native = Environment.GetEnvironmentVariable(Variable);
        ProcessStartInfo start = new(string.IsNullOrEmpty(native) ? "dotnet" : native) { WorkingDirectory = _root, UseShellExecute = false };

        if (string.IsNullOrEmpty(native))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, $"{Assembly}.dll"));

        start.Environment["Urls"] = Address;
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        start.Environment["Imagery__DataFolder"] = Path.Combine(_root, "data");
        start.Environment["Imagery__ModelsFolder"] = Path.Combine(_root, "hub");
        start.Environment["Imagery__ProgramsFolder"] = Path.Combine(_root, "bin");
        start.Environment["Imagery__SpareBytes"] = "0";
        start.Environment["Imagery__Neighbours__0__Name"] = "Cookbook";
        start.Environment["Imagery__Neighbours__0__Models__0"] = "flux2-klein-4b";
        start.Environment["Imagery__Clients__0__Name"] = "tests";
        start.Environment["Imagery__Clients__0__KeyHash"] = HashOf(Key);
        start.Environment["Imagery__Clients__0__CanManageModels"] = "true";
        start.Environment["Imagery__Clients__1__Name"] = "guest";
        start.Environment["Imagery__Clients__1__KeyHash"] = HashOf(DrawingKey);

        return start;
    }

    private async Task<bool> IsHealthyAsync(HttpClient http, CancellationToken cancellationToken)
    {
        if (_process!.HasExited)
            throw new InvalidOperationException($"The Imagery server exited with {_process.ExitCode} before it answered.");

        try
        {
            return (await http.GetAsync($"{Address}/health", cancellationToken)).IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }

    /// <remarks>The file has the size of the real weights and takes no room: nothing is written into it.</remarks>
    private void InstallModel(string repository, string revision, long bytes)
    {
        string transformer = Path.Combine(SnapshotOf(repository, revision), "transformer");

        Directory.CreateDirectory(transformer);
        using FileStream weights = File.Create(Path.Combine(transformer, "model.safetensors"));
        weights.SetLength(bytes);
    }

    /// <remarks>hf keeps the contents of every file in blobs, and the room a repository takes is counted there.</remarks>
    private void WriteUnlisted()
    {
        string blobs = Directory.CreateDirectory(Path.Combine(_root, "hub", "models--somebody--elses", "blobs")).FullName;
        using FileStream weights = File.Create(Path.Combine(blobs, "b1"));
        weights.SetLength(UnlistedBytes);
    }

    /// <summary>A picture with two dark things in it: one on the left half and one on the right.</summary>
    public string WriteScene(string name) =>
        Scene.Write(PlaceOf(name), 1000, 500, new SKRectI(100, 100, 300, 300), new SKRectI(600, 200, 900, 400));

    /// <summary>A picture dark all over, as far from a scene as the network that embeds can tell.</summary>
    public string WriteNight(string name) => Scene.Write(PlaceOf(name), 400, 400, new SKRectI(0, 0, 400, 400));

    /// <summary>A file with words in it, whatever its name says.</summary>
    public string WriteText(string name)
    {
        string file = PlaceOf(name);
        File.WriteAllText(file, "not a picture");

        return file;
    }

    /// <summary>The model that edits: its weights and the adapter beside them.</summary>
    private void InstallEditing()
    {
        string adapter = SnapshotOf("models--lightx2v--Qwen-Image-Edit-2511-Lightning", "107d238d68b8387e32843d0b4a2e24ceb0d3ad86");
        Directory.CreateDirectory(adapter);
        File.WriteAllText(Path.Combine(adapter, "Qwen-Image-Edit-2511-Lightning-8steps-V1.0-bf16.safetensors"), "adapter");
        InstallModel("models--Qwen--Qwen-Image-Edit-2511", "6f3ccc0b56e431dc6a0c2b2039706d7d26f22cb9", 58_554_182_709);
    }

    private void InstallEnlarging()
    {
        string snapshot = SnapshotOf("models--numz--SeedVR2_comfyUI", "09ced71023636e9bc8cdf9cdecfb2625d1e691e8");
        Directory.CreateDirectory(snapshot);
        using FileStream weights = File.Create(Path.Combine(snapshot, "seedvr2_ema_3b_fp16.safetensors"));
        weights.SetLength(7_284_343_622);
        File.WriteAllText(Path.Combine(snapshot, "ema_vae_fp16.safetensors"), "vae");
    }

    private void InstallEmbedding()
    {
        string snapshot = SnapshotOf("models--onnx-community--siglip2-base-patch16-224-ONNX", "dedd1e35000301332db9d8d769b3c0f9d5af72ad");

        StandInNetwork.Write("embedding", Path.Combine(snapshot, "onnx", "vision_model.onnx"), 940_910_985);
        StandInNetwork.Copy("reading.onnx", Path.Combine(snapshot, "onnx", "text_model_fp16.onnx"));
        StandInNetwork.Copy("pieces.model", Path.Combine(snapshot, "tokenizer.model"));
    }

    /// <summary>The models a cutout takes when it names none: one for the subject, one for boxes.</summary>
    private void InstallNetworks()
    {
        string subject = SnapshotOf("models--onnx-community--BiRefNet-ONNX", "534d3c82d3bb8b2f0867db6dfbc3a525b8e42f67");
        string boxes = SnapshotOf("models--metercai--rembg", "b92183597342f7380fbf534b41967695f3febb74");

        StandInNetwork.Write("subject", Path.Combine(subject, "onnx", "model.onnx"), 972_666_916);
        StandInNetwork.Write("looking", Path.Combine(boxes, "inpaint", "sam_vit_b_01ec64.encoder.onnx"), 375_717_880);
        StandInNetwork.Write("outlining", Path.Combine(boxes, "inpaint", "sam_vit_b_01ec64.decoder.onnx"), 375_717_880);
    }

    private string PlaceOf(string name)
    {
        string file = Path.Combine(_root, "sent", name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);

        return file;
    }

    private string SnapshotOf(string repository, string revision) => Path.Combine(_root, "hub", repository, "snapshots", revision);

    private void WriteProgram(string name, string script)
    {
        string program = Path.Combine(Directory.CreateDirectory(Path.Combine(_root, "bin")).FullName, name);

        File.WriteAllText(program, script + "\n");
        File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static string HashOf(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
