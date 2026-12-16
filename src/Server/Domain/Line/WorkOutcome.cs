using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Domain.Line;

/// <summary>What a piece of work ended with: pictures, silhouettes, or a failure.</summary>
/// <remarks>The lists are set and not initialized: the generated reading gives an initialized one that the file lacks null, and an outcome of an earlier server may lack either.</remarks>
internal sealed record WorkOutcome
{
    /// <summary>The pictures of a drawing, or the one an enlargement made.</summary>
    public IReadOnlyList<DrawnPicture> Pictures { get; set; } = [];

    /// <summary>The silhouettes of a cutout.</summary>
    public IReadOnlyList<Silhouette> Silhouettes { get; set; } = [];

    /// <summary>Why it failed; null when it did not.</summary>
    public ImageryRefusal? Failure { get; init; }

    /// <summary>The revision of the weights it was done with.</summary>
    public string? Revision { get; init; }

    /// <summary>The program that did it.</summary>
    public string? Engine { get; init; }

    /// <summary>Whether it has a picture or a silhouette of that number.</summary>
    public bool Holds(int number) =>
        Pictures.Any(picture => picture.Number == number) || Silhouettes.Any(silhouette => silhouette.Number == number);

    /// <summary>An outcome with nothing but a reason.</summary>
    public static WorkOutcome Failed(ImageryRefusal reason) => new() { Failure = reason };
}
