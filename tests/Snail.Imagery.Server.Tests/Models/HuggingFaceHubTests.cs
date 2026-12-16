using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Configuration;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests.Models;

/// <summary>The program hf as the server starts it, over a script that stands in for it.</summary>
public sealed class HuggingFaceHubTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Download_AsksForTheFoldersOfOneRevision()
    {
        ImageryRefusal? failure = await Hub("""echo "$@" > "$HF_HUB_CACHE/told" """).DownloadAsync(ServerFolder.ZImage, CancellationToken.None);

        Assert.Null(failure);
        Assert.Equal(
            $"download Tongyi-MAI/Z-Image-Turbo --revision {ServerFolder.ZImage.Revision} --include text_encoder/* --include tokenizer/* --include transformer/* --include vae/* --json",
            (await File.ReadAllTextAsync(Path.Combine(_folder.Models, "told"))).Trim());
    }

    [Fact]
    public async Task Download_OfAModelWithAnAdapter_AsksForBothRepositories()
    {
        await Hub("""echo "$2 $4 $6" >> "$HF_HUB_CACHE/told" """).DownloadAsync(ServerFolder.Qwen, CancellationToken.None);

        string[] told = await File.ReadAllLinesAsync(Path.Combine(_folder.Models, "told"));

        Assert.Equal(
            [
                "Qwen/Qwen-Image-Edit-2511 6f3ccc0b56e431dc6a0c2b2039706d7d26f22cb9 text_encoder/*",
                "lightx2v/Qwen-Image-Edit-2511-Lightning 107d238d68b8387e32843d0b4a2e24ceb0d3ad86 Qwen-Image-Edit-2511-Lightning-8steps-V1.0-bf16.safetensors"
            ],
            told);
    }

    [Fact]
    public async Task Remove_OfAModelWithAnAdapter_RemovesBothRepositories()
    {
        _folder.InstallModel(ServerFolder.Qwen);
        _folder.InstallAdapter(ServerFolder.Qwen, 1);

        ImageryRefusal? failure = await Hub("""rm -r "$HF_HUB_CACHE/models--$(echo "${3#model/}" | sed 's,/,--,')" """).RemoveAsync(ServerFolder.Qwen, CancellationToken.None);

        Assert.Null(failure);
        Assert.Empty(Directory.GetDirectories(_folder.Models, "models--*Qwen-Image-Edit*"));
    }

    [Fact]
    public async Task Download_WhenHfFails_GivesItsLastWords()
    {
        ImageryRefusal? failure = await Hub("echo 'Error: no route to host' >&2; exit 1").DownloadAsync(ServerFolder.ZImage, CancellationToken.None);

        Assert.Equal(RefusalTypes.Engine, failure!.Type);
        Assert.Contains("no route to host", failure.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Download_WithoutHf_SaysWhereItWasLookedFor()
    {
        ImageryRefusal? failure = await Hub().DownloadAsync(ServerFolder.ZImage, CancellationToken.None);

        Assert.Contains(_folder.Programs, failure!.Error, StringComparison.Ordinal);
    }

    /// <summary>hf ends well when it finds nothing to remove, so the cache is asked and not its exit code.</summary>
    [Fact]
    public async Task Remove_ThatLeavesTheFiles_Fails()
    {
        ImageryRefusal? failure = await Hub("exit 0").RemoveAsync(ServerFolder.Flux, CancellationToken.None);

        Assert.Contains("still in the cache", failure!.Error, StringComparison.Ordinal);
        Assert.True(File.Exists(_folder.WeightsOf(ServerFolder.Flux)));
    }

    /// <summary>A removal that hangs kept the model withdrawn until the server was started again.</summary>
    [Fact]
    public async Task Remove_WhenHfHangs_GivesUp()
    {
        ImageryRefusal? failure = await Hub("sleep 600", new HurriedTime()).RemoveAsync(ServerFolder.Flux, CancellationToken.None);

        Assert.Equal(RefusalTypes.Timeout, failure!.Type);
    }

    /// <summary>What a download stopped in its first seconds leaves, which hf does not see.</summary>
    [Fact]
    public async Task Remove_OfAModelBarelyBegun_ClearsItsFolder()
    {
        string folder = _folder.FolderOf(ServerFolder.ZImage);
        Directory.CreateDirectory(Path.Combine(folder, "trees"));

        ImageryRefusal? failure = await Hub("exit 0").RemoveAsync(ServerFolder.ZImage, CancellationToken.None);

        Assert.Null(failure);
        Assert.False(Directory.Exists(folder));
    }

    private HuggingFaceHub Hub(string script, TimeProvider? time = null)
    {
        _folder.WriteProgram("hf", script);

        return Hub(time);
    }

    private HuggingFaceHub Hub(TimeProvider? time = null)
    {
        IOptions<ServerSettings> settings = Options.Create(new ServerSettings { ProgramsFolder = _folder.Programs, ModelsFolder = _folder.Models });

        return new HuggingFaceHub(settings, new ModelStorage(settings), time ?? TimeProvider.System);
    }
}
