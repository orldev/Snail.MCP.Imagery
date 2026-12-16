using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Domain.Embeddings;

/// <summary>What an engine ended with: a vector or a refusal for every picture or text, or why there are none at all.</summary>
/// <param name="Embeddings">One for everything it was told of.</param>
/// <param name="Failure">Why the batch came to nothing; null when it did not.</param>
internal sealed record EmbeddingResult(IReadOnlyList<Embedding> Embeddings, ImageryRefusal? Failure = null);
