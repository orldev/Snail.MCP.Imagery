using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>The vectors of words.</summary>
internal static class TextVectors
{
    /// <summary>The vectors of <paramref name="texts"/> in their order; none when there are none.</summary>
    public static async Task<IReadOnlyList<KeptText>> OfAsync(IEmbeddings embeddings, IReadOnlyList<string> texts, VectorMaker maker, CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
            return [];

        TextEmbeddingRequest request = new() { Texts = texts, Model = maker.Model };
        EmbeddingReport report = await embeddings.EmbedTextAsync(request, cancellationToken);

        return [.. report.Embeddings.Select(embedding => new KeptText(texts[embedding.Number - 1], embedding.Vector))];
    }
}
