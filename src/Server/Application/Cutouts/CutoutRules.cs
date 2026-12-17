using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Cutouts;

/// <summary>What a request has to be for its picture to be cut out.</summary>
internal static class CutoutRules
{
    /// <summary>What a model has to be for: finding things in boxes when there are some, the subject when there are none.</summary>
    public static ModelPurpose PurposeOf(CutoutRequest request) => request.Boxes.Count > 0 ? ModelPurpose.Boxes : ModelPurpose.Subject;

    /// <summary>Why <paramref name="request"/> cannot be met as it is written; null when it can.</summary>
    /// <remarks>Null is checked although the types say there is none: the generated JSON lets an explicit null through a set property and into a list.</remarks>
    public static ImageryRefusal? ProblemOf(CutoutRequest request)
    {
        if (request.Boxes is null || request.Boxes.Any(box => box is null))
            return Refusals.Arguments("boxes holds null.", "Send a list of boxes, or leave it out for the subject of the picture.");

        if (request.Boxes.Count > CutoutLimits.MaxBoxes)
            return Refusals.Arguments($"{request.Boxes.Count} boxes are asked for; the most is {CutoutLimits.MaxBoxes}.", "Ask for the rest as another cutout.");

        if (request.Boxes.Index().FirstOrDefault(numbered => !IsInside(numbered.Item)) is (var index, { } box))
            return Refusals.Arguments($"Box {index + 1} is not a box in the picture: left {box.Left}, top {box.Top}, right {box.Right}, bottom {box.Bottom}.", "Edges are shares of the picture from 0 to 1, left less than right and top less than bottom.");

        if (!Enum.IsDefined(request.Urgency))
            return Refusals.Arguments("urgency is unknown.", "It is low, normal or high.");

        ModelPurpose purpose = PurposeOf(request);

        return request.Model is { } model && BuiltInModels.Find(model, purpose) is null
            ? Refusals.Arguments(
                purpose == ModelPurpose.Boxes ? $"There is no model '{model}' that cuts by boxes." : $"There is no model '{model}' that cuts out the subject.",
                $"Name one of: {BuiltInModels.NamesFor(purpose)}; or none for the usual one.")
            : null;
    }

    private static bool IsInside(PictureBox box) =>
        box is { Left: >= 0, Top: >= 0, Right: <= 1, Bottom: <= 1 } && box.Left < box.Right && box.Top < box.Bottom;
}
