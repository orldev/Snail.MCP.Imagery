using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Application.Drawings;

/// <summary>Pictures somebody asks for.</summary>
/// <param name="Prompt">The pictures in words.</param>
/// <param name="File">Where the first one goes.</param>
public sealed record DrawingParameters(string Prompt, string File)
{
    /// <summary>How many to draw, when no seeds are named.</summary>
    public int Count { get; init; } = 1;

    /// <summary>The seeds, one picture each; picked here when there are none.</summary>
    public IReadOnlyList<int> Seeds { get; init; } = [];

    /// <summary>Width in pixels; the server's choice when null.</summary>
    public int? Width { get; init; }

    /// <summary>Height in pixels; the server's choice when null.</summary>
    public int? Height { get; init; }

    /// <summary>Steps of the model; its usual ones when null.</summary>
    public int? Steps { get; init; }

    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }

    /// <summary>Whether somebody waits for them.</summary>
    public Urgency Urgency { get; init; }

    /// <summary>The parameters as the Imagery server takes them.</summary>
    public DrawingRequest ToRequest() => new()
    {
        Prompt = Prompt,
        Model = string.IsNullOrWhiteSpace(Model) ? null : Model,
        Width = Width,
        Height = Height,
        Seeds = Seeds.Count > 0 ? Seeds : Picked(),
        Steps = Steps,
        Urgency = Urgency
    };

    private List<int> Picked()
    {
        HashSet<int> seeds = [];

        while (seeds.Count < Count)
            seeds.Add(Random.Shared.Next());

        return [.. seeds];
    }
}
