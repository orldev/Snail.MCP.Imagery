using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Domain;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Drawings;

/// <summary>What a request has to be to be drawn.</summary>
internal static class DrawingRules
{
    /// <summary>Why <paramref name="request"/> cannot be drawn by a model of <paramref name="catalog"/> for <paramref name="purpose"/> as it is written; null when it can.</summary>
    public static ImageryRefusal? ProblemOf(DrawingRequest request, ModelPurpose purpose, ModelCatalog catalog)
    {
        if (string.IsNullOrWhiteSpace(request.Prompt))
            return Refusals.Arguments("prompt is empty.", "Say in words what to draw.");

        if (request.Prompt.Length > DrawingLimits.MaxPromptLength)
            return Refusals.Arguments($"prompt is {request.Prompt.Length} characters long; the most is {DrawingLimits.MaxPromptLength}.");

        if (request.Model is { } model && catalog.Find(model, purpose) is null)
            return Refusals.Arguments(
                purpose == ModelPurpose.Editing ? $"There is no model '{model}' that draws from photos." : $"There is no model '{model}' that draws from words alone.",
                $"Name one of: {catalog.NamesFor(purpose)}; or none for the usual one.");

        if (!Enum.IsDefined(request.Urgency))
            return Refusals.Arguments("urgency is unknown.", "It is low, normal or high.");

        if (request.Steps is < 1 or > DrawingLimits.MaxSteps)
            return Refusals.Arguments($"steps is {request.Steps}; it is from 1 to {DrawingLimits.MaxSteps}.");

        return ProblemOfSide("width", request.Width) ?? ProblemOfSide("height", request.Height) ?? ProblemOfSeeds(request.Seeds);
    }

    private static ImageryRefusal? ProblemOfSide(string name, int? side) =>
        side is null or >= DrawingLimits.MinSide and <= DrawingLimits.MaxSide && (side ?? 0) % DrawingLimits.SideStep == 0
            ? null
            : Refusals.Arguments($"{name} is {side}; it is a multiple of {DrawingLimits.SideStep} from {DrawingLimits.MinSide} to {DrawingLimits.MaxSide}.");

    /// <remarks>Null is checked although the type says there is none: the generated JSON lets an explicit null through a set property.</remarks>
    private static ImageryRefusal? ProblemOfSeeds(IReadOnlyList<int>? seeds)
    {
        if (seeds is null)
            return Refusals.Arguments("seeds is null.", "Send a list of seeds, or leave it out.");

        if (seeds.Count > DrawingLimits.MaxSeeds)
            return Refusals.Arguments($"{seeds.Count} seeds are asked for; the most is {DrawingLimits.MaxSeeds}.", "Ask for the rest as another drawing.");

        if (seeds.Any(seed => seed < 0))
            return Refusals.Arguments("A seed is negative.", "Seeds are 0 or more.");

        return seeds.Distinct().Count() == seeds.Count ? null : Refusals.Arguments("A seed is given twice.", "The same seed draws the same picture: give each one once.");
    }
}
