namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Pictures a client sent in one form, with what to do with them.</summary>
/// <param name="Request">What to do.</param>
/// <param name="Files">The pictures in their order, at least one.</param>
internal sealed record SentBatch<TRequest>(TRequest Request, IReadOnlyList<IFormFile> Files)
    where TRequest : class, new();
