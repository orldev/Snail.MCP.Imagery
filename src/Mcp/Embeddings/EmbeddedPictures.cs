namespace Snail.MCP.Imagery.Embeddings;

/// <summary>The vectors of the pictures of one call.</summary>
/// <param name="Vectors">The pictures that have one, in the order they were named.</param>
/// <param name="Unread">The pictures that have none.</param>
/// <param name="Sent">How many pictures travelled to the server; the others were remembered.</param>
public sealed record EmbeddedPictures(IReadOnlyList<KeptPicture> Vectors, IReadOnlyList<UnreadPicture> Unread, int Sent);
