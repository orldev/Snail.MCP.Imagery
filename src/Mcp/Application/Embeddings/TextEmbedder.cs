using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>The vectors of words.</summary>
internal static class TextEmbedder
{
    /// <summary>The vectors of <paramref name="texts"/> in their order; none when there are none.</summary>
    public static async Task<IReadOnlyList<TextVector>> OfAsync(IEmbeddings embeddings, IReadOnlyList<string> texts, EmbeddingModel model, CancellationToken cancellationToken)
    {
        if (texts.Count == 0)
            return [];

        TextEmbeddingRequest request = new() { Texts = texts, Model = model.Name };
        EmbeddingReport report = await embeddings.EmbedTextAsync(request, cancellationToken);

        return [.. report.Embeddings.Select(embedding => new TextVector(texts[embedding.Number - 1], embedding.Vector))];
    }
}
