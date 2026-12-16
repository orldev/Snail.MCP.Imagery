using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Application.Enlargements;
using Snail.Imagery.Server.Application.Line;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Line;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/enlargements: sending a picture to make larger, following it, reading the larger one and removing it.</summary>
internal static class EnlargementEndpoints
{
    private const string Example = """{"scale": 2}""";

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of enlargements.</summary>
        public IEndpointRouteBuilder MapEnlargements()
        {
            endpoints.MapPut("/enlargements/{id:guid}", AskAsync).WithMetadata(SentPictures.Limit);
            endpoints.MapGet("/enlargements/{id:guid}", FindAsync);
            endpoints.MapDelete("/enlargements/{id:guid}", Remove);
            endpoints.MapGet("/enlargements/{id:guid}/picture", ReadOriginal);
            endpoints.MapGet("/enlargements/{id:guid}/picture/preview", ReadPreview);

            return endpoints;
        }
    }

    private static async Task<IResult> AskAsync(
        Guid id,
        Caller caller,
        HttpRequest request,
        LineDesk desk,
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentPicture<EnlargementRequest>? sent, Refused? unread) = await SentPictures.ReadAsync(request, ServerJson.Default.EnlargementRequest, Example, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        EnlargementRequest enlargement = sent.Request;

        if (EnlargementRules.ProblemOf(enlargement) is { } problem)
            return problem.ToResult();

        await using Stream arriving = sent.File.OpenReadStream();
        string taken = await pictures.TakeInAsync(arriving, cancellationToken);

        try
        {
            SourcePicture? source = SourceFile.Read(taken);

            if ((SourcePicture.ProblemOf(source) ?? EnlargementRules.ProblemOf(source!, enlargement.Scale)) is { } unfit)
                return unfit.ToResult();

            KnownModel model = ModelCatalog.Find(enlargement.Model ?? settings.Value.DefaultFor(ModelPurpose.Enlarging))!;
            Asked asked = desk.Ask(caller.Name, id, new EnlargementTask(enlargement, source!), model, taken);

            return asked.Placed is null
                ? asked.Refusal!.ToResult()
                : TypedResults.Json(EnlargementTask.ReportOf(asked.Placed), ServerJson.Default.EnlargementReport, statusCode: asked.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
        }
        finally
        {
            pictures.Discard(taken);
        }
    }

    private static async Task<IResult> FindAsync(Guid id, string? wait, Caller caller, LineDesk desk, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        PlacedWork? placed = await desk.FindChangedAsync<EnlargementTask>(caller.Name, id, limit, cancellationToken);

        return placed is null ? Refusals.NoEnlargement.ToResult() : TypedResults.Json(EnlargementTask.ReportOf(placed), ServerJson.Default.EnlargementReport);
    }

    private static IResult Remove(Guid id, Caller caller, LineDesk desk) =>
        desk.TryRemove<EnlargementTask>(caller.Name, id) ? TypedResults.NoContent() : Refusals.NoEnlargement.ToResult();

    private static IResult ReadOriginal(Guid id, Caller caller, LineDesk desk, IPictureFolders pictures) =>
        Read(id, PictureKind.Original, caller, desk, pictures);

    private static IResult ReadPreview(Guid id, Caller caller, LineDesk desk, IPictureFolders pictures) =>
        Read(id, PictureKind.Preview, caller, desk, pictures);

    /// <remarks>The outcome decides and not the disk: a file half taken in is not a picture yet.</remarks>
    private static IResult Read(Guid id, PictureKind kind, Caller caller, LineDesk desk, IPictureFolders pictures)
    {
        if (desk.Find<EnlargementTask>(caller.Name, id) is not { } placed)
            return Refusals.NoEnlargement.ToResult();

        string? file = placed.Work.Outcome?.Pictures is [{ } picture] ? pictures.Find(id, picture.Number, kind) : null;

        return PictureAnswers.Of(file, kind) ?? Refusals.NoLargerPicture.ToResult();
    }
}
