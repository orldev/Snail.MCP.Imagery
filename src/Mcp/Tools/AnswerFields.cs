using System.Reflection;
using System.Text.Json.Nodes;
using Snail.MCP.Imagery.Domain;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The fields of the answers a tool writes itself.</summary>
internal static class AnswerFields
{
    /// <summary>The state of this server and of the one behind it.</summary>
    public static JsonObject Of(Diagnosis diagnosis)
    {
        AssemblyName assembly = typeof(AnswerFields).Assembly.GetName();

        return new JsonObject
        {
            ["server"] = assembly.Name,
            ["version"] = assembly.Version?.ToString(3),
            ["runtime"] = Environment.Version.ToString(),
            ["address"] = diagnosis.Address,
            ["imagery"] = diagnosis.Imagery is { } status ? Of(status) : null,
            ["problem"] = diagnosis.Problem
        };
    }

    private static JsonObject Of(ImageryStatus status) => new()
    {
        ["version"] = status.Version,
        ["client"] = status.Client,
        ["engine"] = status.Engine,
        ["isBusy"] = status.IsBusy,
        ["waiting"] = status.Waiting,
        ["freeBytes"] = status.FreeBytes
    };
}
