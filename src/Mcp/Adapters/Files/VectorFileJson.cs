using System.Text.Json.Serialization;
using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Adapters.Files;

/// <summary>The generated JSON of a file of vectors.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(VectorFile))]
internal sealed partial class VectorFileJson : JsonSerializerContext;
