using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>Many pictures somebody wants the same done to.</summary>
/// <param name="Pictures">The pictures, or the folders they lie in.</param>
/// <param name="Folder">Where the results go.</param>
public abstract record BatchParameters(IReadOnlyList<string> Pictures, string Folder)
{
    /// <summary>The model; the server's usual one when it is left out.</summary>
    public string? Model { get; init; }

    /// <summary>Whether somebody waits for it.</summary>
    public Urgency Urgency { get; init; } = Urgency.Low;
}
