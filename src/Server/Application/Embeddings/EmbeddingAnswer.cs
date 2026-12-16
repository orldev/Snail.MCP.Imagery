using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Application.Embeddings;

/// <summary>What a client hears of its batch: the vectors, or why there are none.</summary>
/// <param name="Report">The vectors; null when the batch is refused.</param>
/// <param name="Refusal">Why it is refused; null when it is not.</param>
internal sealed record EmbeddingAnswer(EmbeddingReport? Report, ImageryRefusal? Refusal = null);
