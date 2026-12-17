using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Models;
using Snail.MCP.Imagery.Domain.Models;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The models of the Imagery server: which there are, adding one to the list, bringing one in and taking one away.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="models">What brings them in and takes them away.</param>
[McpServerToolType]
public sealed class ModelTools(Jobs jobs, ModelOperations models)
{
    /// <summary>Lists the models, installed or not.</summary>
    [McpServerTool(Name = "imagery_models", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Models)]
    public async Task<CallToolResult> ModelsAsync(CancellationToken cancellationToken = default) =>
        ToolAnswer.From(await models.AllAsync(cancellationToken), ImageryToolJson.Default.ModelList);

    /// <summary>Puts a model of Hugging Face on the list, without downloading it.</summary>
    [McpServerTool(Name = "imagery_model_add", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Add)]
    public async Task<CallToolResult> AddAsync(
        [Description(ToolDescriptions.Repository)] string repository,
        [Description(ToolDescriptions.AddedPurpose)] AddedPurpose? purpose = null,
        [Description(ToolDescriptions.BaseModel)] string? baseModel = null,
        CancellationToken cancellationToken = default) =>
        ToolAnswer.From(await models.AddAsync(repository, purpose, baseModel, cancellationToken), ImageryToolJson.Default.ImageryModel);

    /// <summary>Downloads a model to the server, as a job.</summary>
    [McpServerTool(Name = "imagery_model_install", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Install)]
    public async Task<CallToolResult> InstallAsync(
        [Description(ToolDescriptions.InstalledName)] string name,
        [Description(ToolDescriptions.InstallWait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Install, models.Installing(name), ImageryToolJson.Default.ImageryModel, wait, cancellationToken);

    /// <summary>Deletes a model from the server.</summary>
    [McpServerTool(Name = "imagery_model_remove", ReadOnly = false, Destructive = true, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Remove)]
    public async Task<CallToolResult> RemoveAsync(
        [Description(ToolDescriptions.RemovedName)] string name,
        [Description(ToolDescriptions.EvenIfUsed)] bool evenIfUsed = false,
        CancellationToken cancellationToken = default) =>
        ToolAnswer.From(await models.RemoveAsync(name, evenIfUsed, cancellationToken), ImageryToolJson.Default.RemovedModel);
}
