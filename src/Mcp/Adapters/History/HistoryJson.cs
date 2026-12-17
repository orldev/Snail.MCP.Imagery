using System.Text.Json.Serialization;
using Snail.MCP.Imagery.Domain.History;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Adapters.History;

/// <summary>The generated JSON of the history on the disk.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(PastWork))]
[JsonSerializable(typeof(HistoryEntry))]
internal sealed partial class HistoryJson : JsonSerializerContext;
