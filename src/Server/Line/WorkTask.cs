using System.Text.Json.Serialization;
using Snail.Imagery.Server.Cutouts;
using Snail.Imagery.Server.Drawings;
using Snail.Imagery.Server.Enlargements;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Line;

/// <summary>What a piece of work is to do, every choice already made.</summary>
/// <remarks>Kept in the line as JSON that names its kind, so a new kind of work needs no column of its own.</remarks>
[JsonDerivedType(typeof(DrawingTask), "drawing")]
[JsonDerivedType(typeof(CutoutTask), "cutout")]
[JsonDerivedType(typeof(EnlargementTask), "enlargement")]
internal abstract record WorkTask
{
    /// <summary>Whether somebody waits for it.</summary>
    [JsonIgnore]
    public abstract Urgency Urgency { get; }

    /// <summary>Whether <paramref name="other"/> comes of the same request, whatever the server chose for either.</summary>
    public abstract bool IsAskedLike(WorkTask other);
}
