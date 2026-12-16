namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>The vectors of the pictures of one call.</summary>
/// <param name="Vectors">The pictures that have one, in the order they were named.</param>
/// <param name="Unread">The pictures that have none.</param>
/// <param name="Sent">How many pictures travelled to the server; the others were remembered.</param>
public sealed record EmbeddedPictures(IReadOnlyList<PictureVector> Vectors, IReadOnlyList<UnreadablePicture> Unread, int Sent)
{
    /// <summary>The most unread pictures an answer names: a folder of broken files must not fill it.</summary>
    private const int MaxNamed = 20;

    /// <summary>The unread pictures an answer names.</summary>
    public IReadOnlyList<UnreadablePicture> FirstUnread => [.. Unread.Take(MaxNamed)];
}
