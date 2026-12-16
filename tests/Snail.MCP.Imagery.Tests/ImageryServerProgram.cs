using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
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

    private const string Assembly = "snail-imagery-server";

    /// <summary>A picture of one pixel: the script writes it for every seed, whatever it was told to draw.</summary>
    private const string Pixel = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==";

    /// <summary>mflux: it names its files the way mflux does, and a prompt of "fail" or "slow" makes it fail or take its time.</summary>
    private const string Drawing =
        $$"""
        #!/bin/sh
        case "$(cat prompt.txt)" in
          fail) echo "out of memory" >&2; exit 3 ;;
          slow) sleep 3 ;;
        esac
        while [ "$1" != "--seed" ]; do shift; done
        shift
        if [ $# -eq 1 ]; then echo {{Pixel}} | base64 -d > drawn.png; exit 0; fi
        for seed in "$@"; do echo {{Pixel}} | base64 -d > "drawn_seed_$seed.png"; done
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

    private readonly string _root = Directory.CreateTempSubdirectory("imagery-program-").FullName;

    private Process? _process;

    public string Address { get; } = $"http://127.0.0.1:{Ports.Free()}";

    public string Pictures => Path.Combine(_root, "saved");

    public async Task InitializeAsync()
    {
        InstallModel("models--black-forest-labs--FLUX.2-klein-4B", "e7b7dc27f91deacad38e78976d1f2b499d76a294", 15_980_130_813);
        InstallNetworks();
        WriteProgram("mflux-generate-flux2", Drawing);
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

    /// <summary>A picture with two dark things in it: one on the left half and one on the right.</summary>
    public string WriteScene(string name) =>
        Scene.Write(Path.Combine(_root, name), 1000, 500, new SKRectI(100, 100, 300, 300), new SKRectI(600, 200, 900, 400));

    /// <summary>The models a cutout takes when it names none: one for the subject, one for boxes.</summary>
    private void InstallNetworks()
    {
        string subject = SnapshotOf("models--onnx-community--BiRefNet-ONNX", "534d3c82d3bb8b2f0867db6dfbc3a525b8e42f67");
        string boxes = SnapshotOf("models--metercai--rembg", "b92183597342f7380fbf534b41967695f3febb74");

        StandInNetwork.Write("subject", Path.Combine(subject, "onnx", "model.onnx"), 972_666_916);
        StandInNetwork.Write("looking", Path.Combine(boxes, "inpaint", "sam_vit_b_01ec64.encoder.onnx"), 375_717_880);
        StandInNetwork.Write("outlining", Path.Combine(boxes, "inpaint", "sam_vit_b_01ec64.decoder.onnx"), 375_717_880);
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
