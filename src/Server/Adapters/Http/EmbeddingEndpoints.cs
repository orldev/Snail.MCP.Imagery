using Snail.Imagery.Server.Application.Embeddings;
using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/embeddings: pictures or words in, vectors out, in one call that leaves nothing behind.</summary>
internal static class EmbeddingEndpoints
{
    private const string Example = """{"model": "siglip2-base-224"}""";

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The address of embeddings.</summary>
        public IEndpointRouteBuilder MapEmbeddings()
        {
            endpoints.MapPost("/embeddings", EmbedAsync).WithMetadata(SentPictures.LimitOf(EmbeddingLimits.MaxBytes));

            return endpoints;
        }
    }

    private static Task<IResult> EmbedAsync(
        Caller caller,
        HttpRequest request,
        EmbeddingQueue queue,
        IPictureFolders pictures,
        ModelChoice models,
        CancellationToken cancellationToken) =>
        SentPictures.IsOfParts(request)
            ? EmbedPicturesAsync(caller, request, queue, pictures, models, cancellationToken)
            : EmbedTextsAsync(caller, request, queue, models, cancellationToken);

    private static async Task<IResult> EmbedTextsAsync(Caller caller, HttpRequest request, EmbeddingQueue queue, ModelChoice models, CancellationToken cancellationToken)
    {
        (TextEmbeddingRequest? sent, HttpRefusal? unread) = await SentTexts.ReadAsync(request, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        if (EmbeddingRules.ProblemOf(sent) is { } problem)
            return problem.ToResult();

        return AnswerOf(await queue.EmbedTextAsync(caller.Name, models.For(sent.Model, ModelPurpose.Embedding), sent.Texts, cancellationToken));
    }

    private static async Task<IResult> EmbedPicturesAsync(
        Caller caller,
        HttpRequest request,
        EmbeddingQueue queue,
        IPictureFolders pictures,
        ModelChoice models,
        CancellationToken cancellationToken)
    {
        (SentBatch<EmbeddingRequest>? sent, HttpRefusal? unread) = await SentPictures.ReadBatchAsync(request, ServerJson.Default.EmbeddingRequest, Example, EmbeddingLimits.MaxBytes, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        if (EmbeddingRules.ProblemOf(sent.Request, sent.Files.Count) is { } problem)
            return problem.ToResult();

        using UploadedFiles uploaded = new(pictures);
        List<ArrivedPicture> arrived = [];

        foreach (IFormFile file in sent.Files)
        {
            ImageryError? unfit = SourcePicture.ProblemOf(await uploaded.TakeInAsync(file, cancellationToken));
            arrived.Add(new ArrivedPicture(uploaded.Paths.Count, uploaded.Paths[^1], unfit));
        }

        return AnswerOf(await queue.EmbedAsync(caller.Name, models.For(sent.Request.Model, ModelPurpose.Embedding), arrived, cancellationToken));
    }

    private static IResult AnswerOf(EmbeddingAnswer answer) =>
        answer.Report is null ? answer.Refusal!.ToResult() : TypedResults.Json(answer.Report, ServerJson.Default.EmbeddingReport);
}
