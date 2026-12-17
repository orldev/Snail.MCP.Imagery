using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.History;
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

    /// <summary>How finished work was done, each work with the fields its kind has and no others.</summary>
    public static JsonObject Of(HistoryList history)
    {
        JsonObject fields = new() { ["works"] = new JsonArray([.. history.Works.Select(Of)]) };

        if (history.Note is { } note)
            fields["note"] = note;

        return fields;
    }

    private static JsonObject Of(PastWork work)
    {
        JsonObject fields = JsonSerializer.SerializeToNode(work.Entry, ImageryToolJson.Default.HistoryEntry)!.AsObject();

        fields["sources"] = new JsonArray([.. work.Sources.Select(source => JsonValue.Create(source.Path))]);
        fields["files"] = new JsonArray([.. work.Files.Select(Of)]);

        foreach (string absent in fields.Where(field => field.Value is null or JsonArray { Count: 0 }).Select(field => field.Key).ToList())
            fields.Remove(absent);

        return fields;
    }

    private static JsonObject Of(WorkFile file) => new() { ["number"] = file.Number, ["file"] = file.Path };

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
