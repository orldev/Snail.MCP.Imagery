using System.Text.Json.Serialization;

namespace Snail.MCP.Imagery.Adapters.Cache;

/// <summary>The generated JSON of the cache of vectors.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(CachedFolder))]
internal sealed partial class VectorCacheJson : JsonSerializerContext;
