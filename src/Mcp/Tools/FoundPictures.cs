using Snail.MCP.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Tools;

/// <summary>What a search ends with.</summary>
/// <param name="Pictures">The nearest pictures, the most alike first.</param>
/// <param name="Compared">How many pictures were compared.</param>
/// <param name="Sent">How many of them travelled to the server now; the others were remembered.</param>
/// <param name="UnreadInAll">How many pictures could not be compared.</param>
/// <param name="Unread">The first of those, and why.</param>
/// <param name="Model">The model that compared them.</param>
public sealed record FoundPictures(IReadOnlyList<FoundPicture> Pictures, int Compared, int Sent, int UnreadInAll, IReadOnlyList<UnreadPicture> Unread, string Model);
