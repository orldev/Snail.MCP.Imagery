namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>How much one batch takes and how much its answer tells.</summary>
public static class BatchLimits
{
    /// <summary>The most pictures of one batch.</summary>
    /// <remarks>Each takes the server seconds or minutes: a folder named by mistake must not keep it busy for days.</remarks>
    public const int MaxPictures = 1000;

    /// <summary>The most drawings of one batch.</summary>
    public const int MaxDrawings = 200;

    /// <summary>The most small copies an answer carries.</summary>
    public const int MaxShown = 8;

    /// <summary>The most items an answer names as done: a batch of hundreds must not fill it.</summary>
    public const int MaxNamed = 50;

    /// <summary>The most failures an answer names.</summary>
    public const int MaxFailuresNamed = 20;
}
