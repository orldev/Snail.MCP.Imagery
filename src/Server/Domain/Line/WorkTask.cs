using System.Text.Json.Serialization;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Line;

/// <summary>What a piece of work is to do, every choice already made.</summary>
/// <remarks>The line knows no kind of work by name: each brings the class that does its tasks and the <see cref="TaskName"/> they are kept under.</remarks>
internal abstract record WorkTask
{
    /// <summary>Whether somebody waits for it.</summary>
    [JsonIgnore]
    public abstract Urgency Urgency { get; }

    /// <summary>Whether <paramref name="other"/> comes of the same request, whatever the server chose for either.</summary>
    public abstract bool IsAskedLike(WorkTask other);
}
