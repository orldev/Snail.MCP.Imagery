using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A model this server knows how to run.</summary>
internal sealed record KnownModel
{
    /// <summary>The name a request gives it; for a model that runs in mflux, its name there too.</summary>
    public required string Name { get; init; }

    /// <summary>The name people know it by.</summary>
    public required string Title { get; init; }

    /// <summary>What it is for.</summary>
    public required ModelPurpose Purpose { get; init; }

    /// <summary>The license of its weights, as an SPDX identifier.</summary>
    public required string License { get; init; }

    /// <summary>Its repository on Hugging Face.</summary>
    public required string Repository { get; init; }

    /// <summary>The revision of the repository it is run with.</summary>
    /// <remarks>mflux 0.24.0 holds each model to one revision and does not look at another, so those that run in it change with mflux.</remarks>
    public required string Revision { get; init; }

    /// <summary>What of the repository it needs: files, and folders that end with /*.</summary>
    public required IReadOnlyList<string> Files { get; init; }

    /// <summary>One more file, from a repository of its own, that teaches the model to draw in fewer steps; null for a model without one.</summary>
    /// <remarks>It belongs to the model and not to a request: without it the number of steps in <see cref="UsualSteps"/> is too small.</remarks>
    public RepositoryFiles? Adapter { get; init; }

    /// <summary>Everything that has to be on the disk to run it.</summary>
    public IReadOnlyList<RepositoryFiles> Parts
    {
        get
        {
            RepositoryFiles own = new(Repository, Revision, Files);

            return Adapter is null ? [own] : [own, Adapter];
        }
    }

    /// <summary>What <see cref="Parts"/> take together at their revisions.</summary>
    /// <remarks>Exact, for it is also how a whole model is told from one whose download stopped in the middle.</remarks>
    public required long Bytes { get; init; }

    /// <summary>Steps it draws in when a request names none; null for a model that does not draw.</summary>
    public int? UsualSteps { get; init; }

    /// <summary>How many numbers its vectors have; null for a model that makes none.</summary>
    public int? Dimensions { get; init; }

    /// <summary>The name of the family it was made from, which tells mflux how to run it; null when mflux knows the model itself.</summary>
    public string? Family { get; init; }

    /// <summary>Whether somebody put it on the list of a running server.</summary>
    public bool IsAdded { get; init; }

    /// <summary>Whether it takes the whole memory of the Mac, so that not even embeddings are made beside it.</summary>
    public bool IsMemoryFilling { get; init; }
}
