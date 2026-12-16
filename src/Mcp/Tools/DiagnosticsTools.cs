using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The state of this server and of the Imagery server behind it.</summary>
/// <param name="check">What looks at it.</param>
[McpServerToolType]
public sealed class DiagnosticsTools(ServerCheck check)
{
    /// <summary>Reports this server, and whether the Imagery server answers and how busy it is.</summary>
    [McpServerTool(Name = "imagery_diagnose", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Diagnose)]
    public async Task<CallToolResult> DiagnoseAsync(CancellationToken cancellationToken = default) =>
        ToolAnswer.Ok(AnswerFields.Of(await check.LookAsync(cancellationToken)));
}
