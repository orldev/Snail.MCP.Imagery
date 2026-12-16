using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Enlargements;

/// <summary>What a request has to be for its picture to be made larger.</summary>
internal static class EnlargementRules
{
    /// <summary>Why <paramref name="request"/> cannot be met as it is written; null when it can.</summary>
    public static ImageryRefusal? ProblemOf(EnlargementRequest request)
    {
        if (request.Scale is < EnlargementLimits.LeastScale or > EnlargementLimits.MostScale)
            return Refusals.Arguments($"scale is {request.Scale}; it is from {EnlargementLimits.LeastScale} to {EnlargementLimits.MostScale}.");

        if (!Enum.IsDefined(request.Urgency))
            return Refusals.Arguments("urgency is unknown.", "It is low, normal or high.");

        return request.Model is { } model && ModelCatalog.Find(model, ModelPurpose.Enlarging) is null
            ? Refusals.Arguments($"There is no model '{model}' that makes pictures larger.", $"Name one of: {ModelCatalog.NamesFor(ModelPurpose.Enlarging)}; or none for the usual one.")
            : null;
    }

    /// <summary>Why <paramref name="source"/> cannot be made <paramref name="scale"/> times larger; null when it can.</summary>
    public static ImageryRefusal? ProblemOf(SourcePicture source, int scale)
    {
        long width = (long)source.Width * scale;
        long height = (long)source.Height * scale;

        return width * height > EnlargementLimits.MostPixels
            ? Refusals.Arguments($"The picture would become {width}x{height}; the most is {EnlargementLimits.MostPixels} pixels.", "Ask for a smaller scale, or send a smaller picture.")
            : null;
    }
}
