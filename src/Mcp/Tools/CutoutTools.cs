using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Cutouts;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Cutting things out of pictures of this machine on the Imagery server.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="remover">What cuts them out.</param>
[McpServerToolType]
public sealed class CutoutTools(Jobs jobs, BackgroundRemover remover)
{
    /// <summary>Cuts the subject or the things in boxes out of a picture and saves them, as a job.</summary>
    [McpServerTool(Name = "imagery_remove_background", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.RemoveBackground)]
    public async Task<CallToolResult> RemoveBackgroundAsync(
        [Description(ToolDescriptions.Picture)] string picture,
        [Description(ToolDescriptions.CutoutFile)] string file,
        [Description(ToolDescriptions.Boxes)] IReadOnlyList<PictureBox>? boxes = null,
        [Description(ToolDescriptions.WithMask)] bool withMask = false,
        [Description(ToolDescriptions.CutoutModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Cutout, remover.Of(new CutoutOrder(picture, file)
        {
            Boxes = boxes ?? [],
            IsMasked = withMask,
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.BackgroundRemoval, wait, cancellationToken);
}
