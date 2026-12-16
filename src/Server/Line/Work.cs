using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Line;

/// <summary>Where a piece of work stands; its client reads the same in the words of its kind.</summary>
internal enum WorkState
{
    /// <summary>Others come before it.</summary>
    Waiting = 0,

    /// <summary>Being done now.</summary>
    Running = 1,

    /// <summary>Finished, and its files can be read.</summary>
    Done = 2,

    /// <summary>Finished with a failure.</summary>
    Failed = 3
}

/// <summary>A piece of work as the line keeps it: what was asked, every choice made for it, and how it went.</summary>
internal sealed record Work
{
    /// <summary>The id the client gave it.</summary>
    public required Guid Id { get; init; }

    /// <summary>The client it belongs to.</summary>
    public required string Client { get; init; }

    /// <summary>What to do.</summary>
    public required WorkTask Task { get; init; }

    /// <summary>Where it stands.</summary>
    public required WorkState State { get; init; }

    /// <summary>The model that does it.</summary>
    public required string Model { get; init; }

    /// <summary>When it was accepted.</summary>
    public required DateTimeOffset AskedAt { get; init; }

    /// <summary>When it began the last time.</summary>
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>When it finished.</summary>
    public DateTimeOffset? EndedAt { get; init; }

    /// <summary>When it is forgotten.</summary>
    public DateTimeOffset? KeptUntil { get; init; }

    /// <summary>What it ended with.</summary>
    public WorkOutcome? Outcome { get; init; }
}

/// <summary>A piece of work and its place in the line.</summary>
/// <param name="Work">The work.</param>
/// <param name="Ahead">How many come before it.</param>
internal sealed record PlacedWork(Work Work, int Ahead);

/// <summary>What a piece of work ended with: pictures, silhouettes, or a failure.</summary>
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

    /// <summary>An outcome with nothing but a reason.</summary>
    public static WorkOutcome Failed(ImageryRefusal reason) => new() { Failure = reason };
}
