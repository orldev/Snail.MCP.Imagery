using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A model mflux runs by its own name, and every model made from it.</summary>
internal sealed record ModelFamily
{
    /// <summary>The name mflux gives it.</summary>
    public required string Name { get; init; }

    /// <summary>The name people know it by.</summary>
    public required string Title { get; init; }

    /// <summary>Its repository on Hugging Face.</summary>
    public required string Repository { get; init; }

    /// <summary>The revision mflux 0.24.0 holds it to; a model made from it is held to none.</summary>
    public required string Revision { get; init; }

    /// <summary>The folders of a repository mflux reads, each ending with /*.</summary>
    public required IReadOnlyList<string> Files { get; init; }

    /// <summary>What it can be used for, the usual use first.</summary>
    public required IReadOnlyList<ModelPurpose> Purposes { get; init; }

    /// <summary>Steps it draws in when a request names none.</summary>
    public required int UsualSteps { get; init; }
}
