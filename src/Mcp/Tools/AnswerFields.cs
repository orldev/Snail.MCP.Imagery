using System.Reflection;
using System.Text.Json.Nodes;
using Snail.MCP.Imagery.Domain;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The fields of the answers a tool writes itself.</summary>
internal static class AnswerFields
{
    /// <summary>The state of this server and of the one behind it.</summary>
    /// <remarks>Both versions carry the commit they were built from, so an answer says which build is installed.</remarks>
    public static JsonObject Of(Diagnosis diagnosis)
    {
        Assembly assembly = typeof(AnswerFields).Assembly;

        return new JsonObject
        {
            ["server"] = assembly.GetName().Name,
            ["version"] = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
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
