namespace Snail.Imagery.Server.Domain.Embeddings;

/// <summary>What an engine is told to turn into vectors when it is words.</summary>
/// <param name="Network">The file of the network that reads words.</param>
/// <param name="Vocabulary">The file of the pieces it knows words by.</param>
/// <param name="Texts">The texts, in their order.</param>
internal sealed record TextEmbeddingInstructions(string Network, string Vocabulary, IReadOnlyList<string> Texts);
