namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>A piece of work as the queue keeps it: what was asked, every choice made for it, and how it went.</summary>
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
    public WorkResult? Result { get; init; }
}
