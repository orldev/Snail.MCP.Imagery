using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Embeddings;

/// <summary>A picture of a batch as it came.</summary>
/// <param name="Number">Its place in the batch, from 1.</param>
/// <param name="File">Where it was written to.</param>
/// <param name="Problem">Why the server does not take it; null when it does.</param>
internal sealed record ArrivedPicture(int Number, string File, ImageryRefusal? Problem);
