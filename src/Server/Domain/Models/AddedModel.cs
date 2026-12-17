using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A model somebody put on the list, as it is written down: what its family says of it is not.</summary>
/// <param name="Name">The name a request gives it.</param>
/// <param name="Family">The name of its family.</param>
/// <param name="Repository">Its repository on Hugging Face.</param>
/// <param name="Revision">The revision it is run with.</param>
/// <param name="License">The license of its weights, as an SPDX identifier.</param>
/// <param name="Purpose">What it is for.</param>
/// <param name="Bytes">What its files take.</param>
internal sealed record AddedModel(string Name, string Family, string Repository, string Revision, string License, ModelPurpose Purpose, long Bytes)
{
    /// <summary>The model this server runs; null when its family is no longer known.</summary>
    /// <remarks>How much memory it takes nobody has measured, so it is held to take all of it.</remarks>
    public KnownModel? Known()
    {
        if (ModelFamilies.Find(Family) is not { } family)
            return null;

        bool isFamilyItself = string.Equals(Repository, family.Repository, StringComparison.Ordinal);
        KnownModel model = new()
        {
            Name = Name,
            Title = isFamilyItself ? family.Title : Repository[(Repository.IndexOf('/', StringComparison.Ordinal) + 1)..],
            Purpose = Purpose,
            License = License,
            Repository = Repository,
            Revision = Revision,
            Files = family.Files,
            Bytes = Bytes,
            UsualSteps = family.UsualSteps,
            Family = isFamilyItself ? null : family.Name,
            IsAdded = true,
            IsMemoryFilling = true
        };

        return model;
    }
}
