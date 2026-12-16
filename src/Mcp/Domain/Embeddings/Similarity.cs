namespace Snail.MCP.Imagery.Domain.Embeddings;

/// <summary>How alike two pictures, or a picture and words, are by their vectors.</summary>
public static class Similarity
{
    /// <summary>The cosine between two vectors of one model, to four digits.</summary>
    /// <remarks>Both are of length 1, so the product is the cosine.</remarks>
    public static double Of(ReadOnlySpan<float> one, ReadOnlySpan<float> other)
    {
        double sum = 0;

        for (int at = 0; at < one.Length; at++)
            sum += one[at] * other[at];

        return Math.Round(sum, 4);
    }
}
