using System.Diagnostics;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Programs;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.HuggingFace;

/// <summary>Hugging Face through its own program hf, the one installed with mflux.</summary>
/// <remarks>
/// The cache keeps one copy of a file for all the models that have it and counts who refers to it: only the library that
/// writes the cache knows how. Z-Image Turbo and FLUX.2 klein share a tokenizer this way.
/// </remarks>
internal sealed class HuggingFaceHub(IOptions<ServerSettings> settings, ModelStorage storage, TimeProvider time) : IModelSource
{
    private const string Name = "hf";

    /// <summary>How long one repository may take to be deleted.</summary>
    /// <remarks>It takes seconds, whatever the size; a program that hangs would keep the model withdrawn for good.</remarks>
    private static readonly TimeSpan RemovalTimeout = TimeSpan.FromMinutes(5);

    private readonly string _program = Path.Combine(ServerSettings.Resolved(settings.Value.ProgramsFolder), Name);

    /// <inheritdoc/>
    public async Task<ImageryRefusal?> DownloadAsync(KnownModel model, CancellationToken cancellationToken)
    {
        foreach (RepositoryFiles part in model.Parts)
        {
            IEnumerable<string> files = part.Files.SelectMany(file => new[] { "--include", file });

            if (await RunAsync(["download", part.Repository, "--revision", part.Revision, .. files, "--json"], cancellationToken) is { } failure)
                return failure;
        }

        return null;
    }

    /// <inheritdoc/>
    public async Task<ImageryRefusal?> RemoveAsync(KnownModel model, CancellationToken cancellationToken)
    {
        foreach (RepositoryFiles part in model.Parts.Where(storage.HasFilesOf))
        {
            if (await RemoveAsync(part, cancellationToken) is { } failure)
                return failure;
        }

        storage.DeleteBegun(model);

        return storage.HasFilesOf(model) ? Failed($"hf said it removed '{model.Name}', and its files are still in the cache.") : null;
    }

    private async Task<ImageryRefusal?> RemoveAsync(RepositoryFiles part, CancellationToken cancellationToken)
    {
        using CancellationTokenSource limit = new(RemovalTimeout, time);
        using CancellationTokenSource stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);

        try
        {
            return await RunAsync(["cache", "rm", $"model/{part.Repository}", "--yes", "--json"], stop.Token);
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            return new ImageryRefusal($"hf did not delete '{part.Repository}' within {RemovalTimeout}.", "Ask for the removal again.", RefusalTypes.Timeout);
        }
    }

    private async Task<ImageryRefusal?> RunAsync(IEnumerable<string> arguments, CancellationToken cancellationToken)
    {
        if (!File.Exists(_program))
            return Failed($"The program that downloads models is not at {_program}.", $"Install mflux on the server, or set '{ServerSettings.SectionName}:{nameof(ServerSettings.ProgramsFolder)}'.");

        ProcessStartInfo start = ProgramRun.StartOf(_program, arguments);

        start.Environment["HF_HUB_CACHE"] = storage.Folder;
        start.Environment["HF_HUB_DISABLE_PROGRESS_BARS"] = "1";
        start.Environment["HF_HUB_DISABLE_TELEMETRY"] = "1";
        ProgramEnd end = await ProgramRun.RunAsync(start, cancellationToken);

        return end.ExitCode == 0 ? null : Failed($"hf ended with the exit code {end.ExitCode}: {end.LastWords}", "Check that the server reaches huggingface.co.");
    }

    private static ImageryRefusal Failed(string error, string? hint = null) => new(error, hint, RefusalTypes.Engine);
}
