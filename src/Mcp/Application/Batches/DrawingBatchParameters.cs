using Snail.MCP.Imagery.Domain.Batches;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Drawings from words somebody wants in one go.</summary>
/// <param name="Drawings">Each with its name, its words and its own settings.</param>
/// <param name="Folder">The folder every file goes into, named after its drawing.</param>
public sealed record DrawingBatchParameters(IReadOnlyList<WantedDrawing> Drawings, string Folder)
{
    /// <summary>How many pictures of each, unless it says otherwise.</summary>
    public int Count { get; init; } = 1;

    /// <summary>Width of each in pixels, unless it says otherwise.</summary>
    public int Width { get; init; }

    /// <summary>Height of each in pixels, unless it says otherwise.</summary>
    public int Height { get; init; }

    /// <summary>Steps of the model; its usual ones when null.</summary>
    public int? Steps { get; init; }

    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }

    /// <summary>Whether somebody waits for them.</summary>
    public Urgency Urgency { get; init; } = Urgency.Low;
}
