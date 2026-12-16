using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>What a piece of work is to do, every choice already made.</summary>
/// <remarks>The queue knows no kind of work by name: each brings the class that does its tasks and the <see cref="TaskName"/> they are kept under.</remarks>
internal abstract record WorkTask
{
    /// <summary>Whether somebody waits for it.</summary>
    public abstract Urgency Urgency { get; }

    /// <summary>Whether <paramref name="other"/> comes of the same request, whatever the server chose for either.</summary>
    public abstract bool IsAskedLike(WorkTask other);
}
