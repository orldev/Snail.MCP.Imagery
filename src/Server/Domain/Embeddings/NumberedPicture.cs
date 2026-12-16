namespace Snail.Imagery.Server.Domain.Embeddings;

/// <summary>A picture of a batch.</summary>
/// <param name="Number">Its place in the batch, from 1.</param>
/// <param name="File">The file of the picture.</param>
internal sealed record NumberedPicture(int Number, string File);
