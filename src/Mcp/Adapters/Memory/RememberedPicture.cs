using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Adapters.Memory;

/// <summary>What the memory of vectors keeps of one picture.</summary>
/// <param name="Stamp">What the picture was when the vector was made.</param>
/// <param name="Vector">The numbers of the vector as bytes, which take a third of the room they take as digits.</param>
public sealed record RememberedPicture(PictureStamp Stamp, byte[] Vector);
