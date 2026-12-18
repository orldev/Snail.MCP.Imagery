namespace Snail.Imagery.Server.Domain.Embeddings;

/// <summary>What an engine is told to turn into vectors.</summary>
/// <param name="Network">The file of the network that looks at pictures.</param>
/// <param name="Pictures">The files of the pictures, one vector each, in this order.</param>
internal sealed record EmbeddingInstructions(string Network, IReadOnlyList<NumberedPicture> Pictures);
