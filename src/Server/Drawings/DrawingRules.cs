using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Drawings;

/// <summary>What a request and its photos have to be to be drawn.</summary>
internal static class DrawingRules
{
    /// <summary>Why <paramref name="request"/> cannot be drawn by a model for <paramref name="purpose"/> as it is written; null when it can.</summary>
    public static Refused? ProblemOf(DrawingRequest request, ModelPurpose purpose)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return Refusals.Arguments("prompt is empty.", "Say in words what to draw.");

        if (request.Prompt.Length > DrawingLimits.MostPromptLength)
            return Refusals.Arguments($"prompt is {request.Prompt.Length} characters long; the most is {DrawingLimits.MostPromptLength}.");

        if (request.Model is { } model && ModelCatalog.Find(model, purpose) is null)
            return Refusals.Arguments(
                purpose == ModelPurpose.Editing ? $"There is no model '{model}' that draws from photos." : $"There is no model '{model}' that draws from words alone.",
                $"Name one of: {ModelCatalog.NamesFor(purpose)}; or none for the usual one.");

        if (!Enum.IsDefined(request.Urgency))
            return Refusals.Arguments("urgency is unknown.", "It is low, normal or high.");

        if (request.Steps is < 1 or > DrawingLimits.MostSteps)
            return Refusals.Arguments($"steps is {request.Steps}; it is from 1 to {DrawingLimits.MostSteps}.");

        return ProblemOfSide("width", request.Width) ?? ProblemOfSide("height", request.Height) ?? ProblemOfSeeds(request.Seeds);
    }

    /// <summary>Why the photo of that <paramref name="number"/> cannot be drawn from; null when it can.</summary>
    public static Refused? ProblemOfPhoto(int number, SourcePicture? photo)
    {
        if (photo is null)
            return Refusals.Arguments($"Photo {number} cannot be read.", "Send whole PNG, JPEG or WebP files.");

        if (Math.Min(photo.Width, photo.Height) < CutoutLimits.LeastSide)
            return Refusals.Arguments($"Photo {number} is {photo.Width}x{photo.Height}; a side is at least {CutoutLimits.LeastSide} pixels.");

        return (long)photo.Width * photo.Height > CutoutLimits.MostPixels
            ? Refusals.Arguments($"Photo {number} is {photo.Width}x{photo.Height}; the most is {CutoutLimits.MostPixels} pixels.", "Send a smaller one.")
            : null;
    }

    private static Refused? ProblemOfSide(string name, int? side) =>
        side is null or >= DrawingLimits.LeastSide and <= DrawingLimits.MostSide && (side ?? 0) % DrawingLimits.SideStep == 0
            ? null
            : Refusals.Arguments($"{name} is {side}; it is a multiple of {DrawingLimits.SideStep} from {DrawingLimits.LeastSide} to {DrawingLimits.MostSide}.");

    /// <remarks>Null is checked although the type says there is none: the generated JSON lets an explicit null through a set property.</remarks>
    private static Refused? ProblemOfSeeds(IReadOnlyList<int>? seeds)
    {
        if (seeds is null)
            return Refusals.Arguments("seeds is null.", "Send a list of seeds, or leave it out.");

        if (seeds.Count > DrawingLimits.MostSeeds)
            return Refusals.Arguments($"{seeds.Count} seeds are asked for; the most is {DrawingLimits.MostSeeds}.", "Ask for the rest as another drawing.");

        if (seeds.Any(seed => seed < 0))
            return Refusals.Arguments("A seed is negative.", "Seeds are 0 or more.");

        return seeds.Distinct().Count() == seeds.Count ? null : Refusals.Arguments("A seed is given twice.", "The same seed draws the same picture: give each one once.");
    }
}
