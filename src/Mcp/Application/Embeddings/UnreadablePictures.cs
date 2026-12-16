using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>Pictures none of which has a vector.</summary>
internal static class UnreadablePictures
{
    /// <summary>Why there is nothing to compare or to save.</summary>
    /// <param name="unread">All the pictures of the call.</param>
    public static AnswerFailure AllOf(IReadOnlyList<UnreadablePicture> unread) =>
        Refusals.Arguments($"None of the {unread.Count} pictures can be read; {unread[0].File}: {unread[0].Reason}", "Name PNG, JPEG or WebP pictures that open.");
}
