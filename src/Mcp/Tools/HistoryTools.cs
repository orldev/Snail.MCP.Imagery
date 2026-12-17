using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application.History;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Tools;

/// <summary>How the pictures of this machine were made.</summary>
/// <param name="history">What finds it.</param>
[McpServerToolType]
public sealed class HistoryTools(HistoryOperations history)
{
    /// <summary>Finds finished work.</summary>
    [McpServerTool(Name = "imagery_history", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description(ToolDescriptions.History)]
    public async Task<CallToolResult> HistoryAsync(
        [Description(ToolDescriptions.PastWords)] string? words = null,
        [Description(ToolDescriptions.MadeFile)] string? file = null,
        [Description(ToolDescriptions.Kind)] WorkKind? kind = null,
        [Description(ToolDescriptions.Since)] DateOnly? since = null,
        [Description(ToolDescriptions.Until)] DateOnly? until = null,
        [Description(ToolDescriptions.MostWorks)] int most = HistoryParameters.DefaultFound,
        CancellationToken cancellationToken = default)
    {
        HistoryParameters parameters = new()
        {
            Words = words,
            File = file,
            Kind = kind,
            Since = since,
            Until = until,
            Most = most
        };

        return ToolAnswer.From(await history.FindAsync(parameters, cancellationToken), AnswerFields.Of);
    }
}
