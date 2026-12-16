using System.Text.Json.Serialization;

namespace Snail.MCP.Imagery.Embeddings;

/// <summary>The generated JSON of the memory of vectors.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(RememberedFolder))]
internal sealed partial class VectorMemoryJson : JsonSerializerContext;
