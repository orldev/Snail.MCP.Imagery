using System.Text.Json.Serialization;
using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Adapters.Cache;

/// <summary>What the cache of vectors keeps of one picture.</summary>
/// <param name="Version">What the picture was when the vector was made; the files on the disk call it the stamp.</param>
/// <param name="Vector">The numbers of the vector as bytes, which take a third of the room they take as digits.</param>
public sealed record CachedPicture([property: JsonPropertyName("stamp")] FileVersion Version, byte[] Vector);
