using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Drawings;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Drawing pictures on the Imagery server and saving them on this machine.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="drawings">What draws.</param>
[McpServerToolType]
public sealed class PictureTools(Jobs jobs, DrawingJobs drawings)
{
    /// <summary>Draws pictures and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_generate", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Generate)]
    public async Task<CallToolResult> GenerateAsync(
        [Description(ToolDescriptions.Prompt)] string prompt,
        [Description(ToolDescriptions.File)] string file,
        [Description(ToolDescriptions.Width)] int width = DrawingLimits.DefaultSide,
        [Description(ToolDescriptions.Height)] int height = DrawingLimits.DefaultSide,
        [Description(ToolDescriptions.Count)] int count = 1,
        [Description(ToolDescriptions.Seeds)] IReadOnlyList<int>? seeds = null,
        [Description(ToolDescriptions.Steps)] int? steps = null,
        [Description(ToolDescriptions.Model)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Generate, drawings.FromWords(new DrawingParameters(prompt, file)
        {
            Count = count,
            Seeds = seeds ?? [],
            Width = width,
            Height = height,
            Steps = steps,
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.DrawingResult, wait, cancellationToken);

    /// <summary>Draws pictures from photos and words about them and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_edit", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Edit)]
    public async Task<CallToolResult> EditAsync(
        [Description(ToolDescriptions.EditPrompt)] string prompt,
        [Description(ToolDescriptions.Photos)] IReadOnlyList<string> photos,
        [Description(ToolDescriptions.EditedFile)] string file,
        [Description(ToolDescriptions.EditedWidth)] int? width = null,
        [Description(ToolDescriptions.EditedHeight)] int? height = null,
        [Description(ToolDescriptions.Count)] int count = 1,
        [Description(ToolDescriptions.EditSeeds)] IReadOnlyList<int>? seeds = null,
        [Description(ToolDescriptions.Steps)] int? steps = null,
        [Description(ToolDescriptions.EditingModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Edit, drawings.FromPhotos(photos, new DrawingParameters(prompt, file)
        {
            Count = count,
            Seeds = seeds ?? [],
            Width = width,
            Height = height,
            Steps = steps,
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.DrawingResult, wait, cancellationToken);
}
