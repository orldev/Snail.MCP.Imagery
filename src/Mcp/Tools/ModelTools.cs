using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The models of the Imagery server: which there are, bringing one in and taking one away.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
[McpServerToolType]
public sealed class ModelTools(Jobs jobs, IImageryClient? imagery = null)
{
    /// <summary>The kind of job an installation is, in its resource job://imagery/install/&lt;id&gt;.</summary>
    public const string InstallKind = "install";

    /// <summary>Lists the models, installed or not.</summary>
    [McpServerTool(Name = "imagery_models", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Models)]
    public async Task<CallToolResult> ModelsAsync(CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<ModelList>());

        try
        {
            ModelList models = new(await imagery.Models.GetAllAsync(cancellationToken));

            return ToolAnswer.Ok(models, ImageryToolJson.Default.ModelList);
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ToolAnswer.Failed(ImageryFailures.Of(failure).As<ModelList>());
        }
    }

    /// <summary>Downloads a model to the server, as a job.</summary>
    [McpServerTool(Name = "imagery_model_install", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Install)]
    public async Task<CallToolResult> InstallAsync(
        [Description(ToolDescriptions.InstalledName)] string name,
        [Description(ToolDescriptions.InstallWait)] int wait = 60,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<ImageryModel>());

        if ((ProblemOf(name) ?? ToolArguments.ProblemOfWait(wait)) is { } problem)
            return ToolAnswer.Failed(problem.As<ImageryModel>());

        Job job = jobs.Start(InstallKind, (progress, token) => InstallAsync(imagery, name, progress, token), ImageryToolJson.Default.ImageryModel);
        JobReport report = await job.ForAsync(TimeSpan.FromSeconds(wait), cancellationToken);

        return JobAnswer.Envelope(report);
    }

    /// <summary>Deletes a model from the server.</summary>
    [McpServerTool(Name = "imagery_model_remove", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Remove)]
    public async Task<CallToolResult> RemoveAsync(
        [Description(ToolDescriptions.RemovedName)] string name,
        [Description(ToolDescriptions.EvenIfUsed)] bool evenIfUsed = false,
        CancellationToken cancellationToken = default)
    {
        if (imagery is null)
            return ToolAnswer.Failed(ImageryFailures.NotConfigured.As<RemovedModel>());

        if (ProblemOf(name) is { } problem)
            return ToolAnswer.Failed(problem.As<RemovedModel>());

        try
        {
            return await imagery.Models.TryRemoveAsync(name, evenIfUsed, cancellationToken)
                ? ToolAnswer.Ok(new RemovedModel(name), ImageryToolJson.Default.RemovedModel)
                : ToolAnswer.Failed(Answer.Failed($"The server has no model '{name}' to remove.", "imagery_models lists the models and says which are installed.", RefusalTypes.NotFound).As<RemovedModel>());
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ToolAnswer.Failed(ImageryFailures.Of(failure).As<RemovedModel>());
        }
    }

    private static async Task<Answer<ImageryModel>> InstallAsync(IImageryClient imagery, string name, IProgress<JobProgress> progress, CancellationToken cancellationToken)
    {
        try
        {
            ImageryModel model = await imagery.Models.InstallAsync(name, new Told(progress), cancellationToken);

            return model.Installation?.Failure is { } failure ? ImageryFailures.Of(failure) : Answer.Ok(model);
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            return ImageryFailures.Of(failure);
        }
    }

    private static AnswerFailure? ProblemOf(string name) =>
        string.IsNullOrWhiteSpace(name) ? ToolArguments.Failed("name is empty.", "Name a model imagery_models lists.") : null;

    /// <summary>How far a download is, told as the progress of its job.</summary>
    private sealed class Told(IProgress<JobProgress> progress) : IProgress<ImageryModel>
    {
        private const double Gigabyte = 1e9;

        public void Report(ImageryModel value)
        {
            if (value.Installation is not { Failure: null } installation)
                return;

            string done = string.Create(CultureInfo.InvariantCulture, $"{installation.DoneBytes / Gigabyte:F1} of {value.Bytes / Gigabyte:F1} GB");
            progress.Report(new JobProgress(installation.DoneBytes, value.Bytes, $"downloading, {done}"));
        }
    }
}
