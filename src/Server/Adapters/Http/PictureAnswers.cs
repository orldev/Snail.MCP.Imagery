using Snail.Imagery.Server.Domain.Pictures;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>How a file of a piece of work is answered with.</summary>
internal static class PictureAnswers
{
    /// <summary>The answer with a file of that kind; null when there is no file.</summary>
    public static IResult? Of(string? file, PictureKind kind) => file is null ? null : TypedResults.PhysicalFile(file, kind.MediaType);
}
