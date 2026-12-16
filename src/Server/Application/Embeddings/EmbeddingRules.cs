using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Embeddings;

/// <summary>What a batch has to be to be turned into vectors.</summary>
internal static class EmbeddingRules
{
    /// <summary>Why a batch of <paramref name="count"/> pictures cannot be met as it is asked for; null when it can.</summary>
    public static ImageryRefusal? ProblemOf(EmbeddingRequest request, int count)
    {
        if (count > EmbeddingLimits.MostPictures)
            return Refusals.Arguments($"{count} pictures are sent; the most is {EmbeddingLimits.MostPictures}.", "Send the rest as another batch.");

        return ProblemOf(request.Model);
    }

    /// <summary>Why a batch of texts cannot be met as it is asked for; null when it can.</summary>
    /// <remarks>One bad text refuses them all, unlike a bad picture: a client writes its texts, and a file comes to it as it is.</remarks>
    public static ImageryRefusal? ProblemOf(TextEmbeddingRequest request)
    {
        if (request.Texts.Count is 0 or > EmbeddingLimits.MostTexts)
            return Refusals.Arguments($"{request.Texts.Count} texts are sent; it is 1 to {EmbeddingLimits.MostTexts}.", "Send the rest as another batch.");

        foreach ((int index, string text) in request.Texts.Index())
        {
            if (string.IsNullOrWhiteSpace(text))
                return Refusals.Arguments($"Text {index + 1} is empty.", "Say in words what a picture shows.");

            if (text.Length > EmbeddingLimits.MostTextLength)
                return Refusals.Arguments($"Text {index + 1} has {text.Length} characters; the most is {EmbeddingLimits.MostTextLength}.", "Say it shorter: the model reads the first 30 to 50 words.");
        }

        return ProblemOf(request.Model);
    }

    private static ImageryRefusal? ProblemOf(string? model) =>
        model is not null && ModelCatalog.Find(model, ModelPurpose.Embedding) is null
            ? Refusals.Arguments($"There is no model '{model}' that makes vectors.", $"Name one of: {ModelCatalog.NamesFor(ModelPurpose.Embedding)}; or none for the usual one.")
            : null;
}
