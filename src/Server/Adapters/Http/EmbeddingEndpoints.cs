using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Application.Embeddings;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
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
            endpoints.MapPost("/embeddings", EmbedAsync).WithMetadata(SentPictures.LimitOf(EmbeddingLimits.MostBytes));

            return endpoints;
        }
    }

    private static Task<IResult> EmbedAsync(
        Caller caller,
        HttpRequest request,
        EmbeddingDesk desk,
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken) =>
        SentPictures.IsOfParts(request)
            ? EmbedPicturesAsync(caller, request, desk, pictures, settings.Value, cancellationToken)
            : EmbedTextsAsync(caller, request, desk, settings.Value, cancellationToken);

    private static async Task<IResult> EmbedTextsAsync(Caller caller, HttpRequest request, EmbeddingDesk desk, ServerSettings settings, CancellationToken cancellationToken)
    {
        (TextEmbeddingRequest? sent, Refused? unread) = await SentTexts.ReadAsync(request, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        if (EmbeddingRules.ProblemOf(sent) is { } problem)
            return problem.ToResult();

        return AnswerOf(await desk.EmbedTextAsync(caller.Name, ModelFor(sent.Model, settings), sent.Texts, cancellationToken));
    }

    private static async Task<IResult> EmbedPicturesAsync(
        Caller caller,
        HttpRequest request,
        EmbeddingDesk desk,
        IPictureFolders pictures,
        ServerSettings settings,
        CancellationToken cancellationToken)
    {
        (SentBatch<EmbeddingRequest>? sent, Refused? unread) = await SentPictures.ReadBatchAsync(request, ServerJson.Default.EmbeddingRequest, Example, EmbeddingLimits.MostBytes, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        if (EmbeddingRules.ProblemOf(sent.Request, sent.Files.Count) is { } problem)
            return problem.ToResult();

        List<ArrivedPicture> arrived = [];

        try
        {
            foreach (IFormFile file in sent.Files)
                arrived.Add(await TakenInAsync(file, arrived.Count + 1, pictures, cancellationToken));

            return AnswerOf(await desk.EmbedAsync(caller.Name, ModelFor(sent.Request.Model, settings), arrived, cancellationToken));
        }
        finally
        {
            arrived.ForEach(picture => pictures.Discard(picture.File));
        }
    }

    private static KnownModel ModelFor(string? name, ServerSettings settings) => ModelCatalog.Find(name ?? settings.DefaultFor(ModelPurpose.Embedding))!;

    private static IResult AnswerOf(Embedded embedded) =>
        embedded.Report is null ? embedded.Refusal!.ToResult() : TypedResults.Json(embedded.Report, ServerJson.Default.EmbeddingReport);

    private static async Task<ArrivedPicture> TakenInAsync(IFormFile file, int number, IPictureFolders pictures, CancellationToken cancellationToken)
    {
        await using Stream arriving = file.OpenReadStream();
        string taken = await pictures.TakeInAsync(arriving, cancellationToken);

        return new ArrivedPicture(number, taken, SourcePicture.ProblemOf(SourceFile.Read(taken)));
    }
}
