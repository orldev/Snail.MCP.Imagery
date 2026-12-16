using Snail.Imagery.Server.Domain.Embeddings;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>The program that turns pictures and words into vectors.</summary>
internal interface IEmbeddingEngine
{
    /// <summary>Its name and version.</summary>
    string Version { get; }

    /// <summary>Turns pictures into vectors of length 1; cancelling stops the program.</summary>
    Task<EmbeddingResult> EmbedAsync(EmbeddingInstructions task, CancellationToken cancellationToken);

    /// <summary>Turns texts into vectors of length 1 that compare with those of pictures; cancelling stops the program.</summary>
    Task<EmbeddingResult> EmbedTextAsync(TextEmbeddingInstructions task, CancellationToken cancellationToken);
}
