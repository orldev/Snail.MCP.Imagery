namespace Snail.MCP.Imagery.Domain.Batches;

/// <summary>An item of a batch nothing came of.</summary>
/// <param name="Name">The absolute path of the picture, or the name of the drawing.</param>
/// <param name="Type">The type of the failure.</param>
/// <param name="Reason">What went wrong.</param>
public sealed record FailedItem(string Name, string Type, string Reason)
{
    /// <summary>The files it saved before it failed, which lie on the disk and are named nowhere else.</summary>
    public IReadOnlyList<string> Saved { get; init; } = [];
}
