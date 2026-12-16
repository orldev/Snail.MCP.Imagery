using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Enlargements;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Making pictures of this machine larger on the Imagery server.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="enlargements">What makes them larger.</param>
[McpServerToolType]
public sealed class EnlargementTools(Jobs jobs, EnlargementJobs enlargements)
{
    /// <summary>Makes a picture larger and saves it, as a job.</summary>
    [McpServerTool(Name = "imagery_enlarge", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Enlarge)]
    public async Task<CallToolResult> EnlargeAsync(
        [Description(ToolDescriptions.EnlargedPicture)] string picture,
        [Description(ToolDescriptions.EnlargedFile)] string file,
        [Description(ToolDescriptions.Scale)] int scale = EnlargementLimits.MinScale,
        [Description(ToolDescriptions.EnlargingModel)] string? model = null,
        [Description(ToolDescriptions.Urgency)] Urgency urgency = Urgency.Normal,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Enlarge, enlargements.Of(new EnlargementParameters(picture, file, scale)
        {
            Model = model,
            Urgency = urgency
        }), ImageryToolJson.Default.EnlargementResult, wait, cancellationToken);
}
