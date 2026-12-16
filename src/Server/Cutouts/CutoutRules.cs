using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Cutouts;

/// <summary>What a request and its picture have to be to be cut out.</summary>
internal static class CutoutRules
{
    /// <summary>What a model has to be for: finding things in boxes when there are some, the subject when there are none.</summary>
    public static ModelPurpose PurposeOf(CutoutRequest request) => request.Boxes.Count > 0 ? ModelPurpose.Boxes : ModelPurpose.Subject;

    /// <summary>Why <paramref name="request"/> cannot be met as it is written; null when it can.</summary>
    /// <remarks>Null is checked although the types say there is none: the generated JSON lets an explicit null through a set property and into a list.</remarks>
    public static Refused? ProblemOf(CutoutRequest request)
    {
        if (request.Boxes is null || request.Boxes.Any(box => box is null))
            return Refusals.Arguments("boxes holds null.", "Send a list of boxes, or leave it out for the subject of the picture.");

        if (request.Boxes.Count > CutoutLimits.MostBoxes)
            return Refusals.Arguments($"{request.Boxes.Count} boxes are asked for; the most is {CutoutLimits.MostBoxes}.", "Ask for the rest as another cutout.");

        if (request.Boxes.FirstOrDefault(box => !IsInside(box)) is { } outside)
            return Refusals.Arguments($"{outside} is not a box in the picture.", "Edges are shares of the picture from 0 to 1, left less than right and top less than bottom.");

        if (!Enum.IsDefined(request.Urgency))
            return Refusals.Arguments("urgency is unknown.", "It is low, normal or high.");

        ModelPurpose purpose = PurposeOf(request);

        return request.Model is { } model && ModelCatalog.Find(model, purpose) is null
            ? Refusals.Arguments(
                purpose == ModelPurpose.Boxes ? $"There is no model '{model}' that cuts by boxes." : $"There is no model '{model}' that cuts out the subject.",
                $"Name one of: {ModelCatalog.NamesFor(purpose)}; or none for the usual one.")
            : null;
    }

    /// <summary>Why <paramref name="source"/> cannot be cut out; null when it can.</summary>
    public static Refused? ProblemOf(SourcePicture? source)
    {
        if (source is null)
            return Refusals.Arguments("The picture cannot be read.", "Send a whole PNG, JPEG or WebP file as the part 'picture'.");

        if (Math.Min(source.Width, source.Height) < CutoutLimits.LeastSide)
            return Refusals.Arguments($"The picture is {source.Width}x{source.Height}; a side is at least {CutoutLimits.LeastSide} pixels.");

        return (long)source.Width * source.Height > CutoutLimits.MostPixels
            ? Refusals.Arguments($"The picture is {source.Width}x{source.Height}; the most is {CutoutLimits.MostPixels} pixels.", "Send a smaller one.")
            : null;
    }

    private static bool IsInside(PictureBox box) =>
        box is { Left: >= 0, Top: >= 0, Right: <= 1, Bottom: <= 1 } && box.Left < box.Right && box.Top < box.Bottom;
}
