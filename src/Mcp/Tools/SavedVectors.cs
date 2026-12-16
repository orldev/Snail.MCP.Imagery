using Snail.MCP.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Tools;

/// <summary>What turning pictures and texts into vectors ends with.</summary>
/// <param name="File">The absolute path of the file of vectors.</param>
/// <param name="Pictures">How many pictures it holds.</param>
/// <param name="Texts">How many texts it holds.</param>
/// <param name="Dimensions">How many numbers each vector has.</param>
/// <param name="Model">The model that made the vectors.</param>
/// <param name="Revision">The revision of its weights.</param>
/// <param name="Sent">How many pictures travelled to the server now; the others were remembered.</param>
/// <param name="UnreadInAll">How many pictures have no vector.</param>
/// <param name="Unread">The first of those, and why.</param>
public sealed record SavedVectors(
    string File,
    int Pictures,
    int Texts,
    int Dimensions,
    string Model,
    string Revision,
    int Sent,
    int UnreadInAll,
    IReadOnlyList<UnreadPicture> Unread);
