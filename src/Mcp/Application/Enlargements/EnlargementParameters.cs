using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.MCP.Imagery.Application.Enlargements;

/// <summary>A picture somebody wants larger.</summary>
/// <param name="Picture">The absolute path of the picture to enlarge.</param>
/// <param name="File">Where the larger one goes.</param>
/// <param name="Scale">How many times larger its sides become.</param>
public sealed record EnlargementParameters(string Picture, string File, int Scale)
{
    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }

    /// <summary>Whether somebody waits for it.</summary>
    public Urgency Urgency { get; init; }

    /// <summary>The parameters as the Imagery server takes them.</summary>
    public EnlargementRequest ToRequest() => new()
    {
        Scale = Scale,
        Model = string.IsNullOrWhiteSpace(Model) ? null : Model,
        Urgency = Urgency
    };
}
