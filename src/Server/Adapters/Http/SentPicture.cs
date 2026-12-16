namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>A picture a client sent in a form, with what to do with it.</summary>
/// <param name="Request">What to do.</param>
/// <param name="File">The picture.</param>
internal sealed record SentPicture<TRequest>(TRequest Request, IFormFile File)
    where TRequest : class, new();
