using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Application.Ports;

/// <summary>The vectors made before, so that a picture travels to the Imagery server once.</summary>
public interface IVectorMemory
{
    /// <summary>The vectors remembered of those <paramref name="pictures"/> that have not changed since.</summary>
    IReadOnlyDictionary<string, ReadOnlyMemory<float>> Recall(IReadOnlyList<string> pictures, VectorMaker maker);

    /// <summary>Keeps <paramref name="vectors"/> beside those of the same folders, and forgets pictures that are gone.</summary>
    void Remember(IReadOnlyList<StampedVector> vectors, VectorMaker maker);
}
