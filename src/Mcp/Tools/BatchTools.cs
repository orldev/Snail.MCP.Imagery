using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Batches;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Drawing many pictures, or doing the same to many of this machine, in one call.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="batches">What does it to each of them.</param>
/// <param name="drawn">What draws many of them.</param>
[McpServerToolType]
public sealed class BatchTools(Jobs jobs, BatchJobs batches, DrawingBatchJobs drawn)
{
    /// <summary>Draws many pictures, each from words of its own, and saves them in one folder, as a job.</summary>
    [McpServerTool(Name = "imagery_generate_batch", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.GenerateMany)]
    public async Task<CallToolResult> GenerateManyAsync(
        [Description(ToolDescriptions.WantedDrawings)] IReadOnlyList<WantedDrawing> drawings,
        [Description(ToolDescriptions.DrawingsFolder)] string folder,
        [Description(ToolDescriptions.EachWidth)] int width = DrawingLimits.DefaultSide,
        [Description(ToolDescriptions.EachHeight)] int height = DrawingLimits.DefaultSide,
        [Description(ToolDescriptions.EachCount)] int count = 1,
        [Description(ToolDescriptions.Steps)] int? steps = null,
        [Description(ToolDescriptions.Model)] string? model = null,
        [Description(ToolDescriptions.BatchUrgency)] Urgency urgency = Urgency.Low,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Generate, drawn.Of(new DrawingBatchParameters(drawings, folder)
        {
            Count = count,
            Width = width,
            Height = height,
            Steps = steps,
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.BatchResultBatchedDrawing, wait, cancellationToken);

    /// <summary>Cuts the subject out of every picture and saves them in one folder, as a job.</summary>
    [McpServerTool(Name = "imagery_remove_background_batch", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.RemoveBackgrounds)]
    public async Task<CallToolResult> RemoveBackgroundsAsync(
        [Description(ToolDescriptions.BatchedPictures)] IReadOnlyList<string> pictures,
        [Description(ToolDescriptions.BatchFolder)] string folder,
        [Description(ToolDescriptions.WithMasks)] bool withMask = false,
        [Description(ToolDescriptions.SubjectModel)] string? model = null,
        [Description(ToolDescriptions.BatchUrgency)] Urgency urgency = Urgency.Low,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Cutout, batches.Of(new CutoutBatchParameters(pictures, folder)
        {
            IsMasked = withMask,
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.BatchResultBatchedPicture, wait, cancellationToken);

    /// <summary>Makes every picture larger and saves them in one folder, as a job.</summary>
    [McpServerTool(Name = "imagery_enlarge_batch", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.EnlargeMany)]
    public async Task<CallToolResult> EnlargeManyAsync(
        [Description(ToolDescriptions.BatchedPictures)] IReadOnlyList<string> pictures,
        [Description(ToolDescriptions.BatchFolder)] string folder,
        [Description(ToolDescriptions.Scale)] int scale = EnlargementLimits.MinScale,
        [Description(ToolDescriptions.EnlargingModel)] string? model = null,
        [Description(ToolDescriptions.BatchUrgency)] Urgency urgency = Urgency.Low,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Enlarge, batches.Of(new EnlargementBatchParameters(pictures, folder, scale)
        {
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.BatchResultBatchedPicture, wait, cancellationToken);
}
