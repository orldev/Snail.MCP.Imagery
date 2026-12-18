using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.MCP.Imagery.Application.Cutouts;

/// <summary>Things somebody wants cut out of a picture.</summary>
/// <param name="Picture">The absolute path of the picture to cut from.</param>
/// <param name="File">Where the first thing goes.</param>
public sealed record CutoutParameters(string Picture, string File)
{
    /// <summary>The boxes around the things; none to cut out the subject.</summary>
    public IReadOnlyList<Box> Boxes { get; init; } = [];

    /// <summary>Whether a mask goes beside each thing.</summary>
    public bool IsMasked { get; init; }

    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }

    /// <summary>Whether somebody waits for it.</summary>
    public Urgency Urgency { get; init; }

    /// <summary>The parameters as the Imagery server takes them.</summary>
    public CutoutRequest ToRequest() => new()
    {
        Boxes = Boxes,
        Model = string.IsNullOrWhiteSpace(Model) ? null : Model,
        Urgency = Urgency
    };
}
