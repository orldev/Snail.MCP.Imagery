using System.ComponentModel;
using System.Reflection;
using System.Text.Json.Nodes;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The state of this server and of the Imagery server behind it.</summary>
/// <param name="settings">Where the Imagery server is.</param>
/// <param name="imagery">The Imagery server; null when none is set.</param>
[McpServerToolType]
public sealed class DiagnosticsTools(ImagerySettings settings, IImageryClient? imagery = null)
{
    /// <summary>Reports this server, and whether the Imagery server answers and how busy it is.</summary>
    /// <remarks>An Imagery server that does not answer is a finding and not a failure: this is the tool that says so.</remarks>
    [McpServerTool(Name = "imagery_diagnose", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Diagnose)]
    public async Task<CallToolResult> DiagnoseAsync(CancellationToken cancellationToken = default)
    {
        AssemblyName assembly = typeof(DiagnosticsTools).Assembly.GetName();
        JsonObject state = new()
        {
            ["server"] = assembly.Name,
            ["version"] = assembly.Version?.ToString(3),
            ["runtime"] = Environment.Version.ToString(),
            ["address"] = settings.HasServer ? settings.Address : null,
            ["imagery"] = null,
            ["problem"] = null
        };

        if (imagery is null)
        {
            state["problem"] = ImagerySettings.WhatToSet;

            return ToolAnswer.Ok(state);
        }

        try
        {
            state["imagery"] = Described(await imagery.GetStatusAsync(cancellationToken));
        }
        catch (Exception failure) when (ImageryFailures.IsOf(failure, cancellationToken))
        {
            AnswerFailure said = ImageryFailures.Of(failure);
            state["problem"] = $"{said.Error} {said.Hint}".TrimEnd();
        }

        return ToolAnswer.Ok(state);
    }

    private static JsonObject Described(ImageryStatus status) => new()
    {
        ["version"] = status.Version,
        ["client"] = status.Client,
        ["engine"] = status.Engine,
        ["isBusy"] = status.IsBusy,
        ["waiting"] = status.Waiting,
        ["freeBytes"] = status.FreeBytes
    };
}
