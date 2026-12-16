using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Access;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Cutouts;

/// <summary>/cutouts: sending a picture to cut out of, following it, reading its silhouettes and removing it.</summary>
internal static class CutoutEndpoints
{
    private const string Example = """{"boxes": [{"left": 0.1, "top": 0.2, "right": 0.5, "bottom": 0.6}]}""";

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of cutouts.</summary>
        public IEndpointRouteBuilder MapCutouts()
        {
            endpoints.MapPut("/cutouts/{id:guid}", AskAsync).WithMetadata(SentPictures.Limit);
            endpoints.MapGet("/cutouts/{id:guid}", FindAsync);
            endpoints.MapDelete("/cutouts/{id:guid}", Remove);
            endpoints.MapGet("/cutouts/{id:guid}/silhouettes/{number:int}", ReadCutout);
            endpoints.MapGet("/cutouts/{id:guid}/silhouettes/{number:int}/mask", ReadMask);
            endpoints.MapGet("/cutouts/{id:guid}/silhouettes/{number:int}/preview", ReadPreview);

            return endpoints;
        }
    }

    private static async Task<IResult> AskAsync(
        Guid id,
        Caller caller,
        HttpRequest request,
        LineDesk desk,
        PictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentPicture<CutoutRequest>? sent, Refused? unread) = await SentPictures.ReadAsync(request, ServerJson.Default.CutoutRequest, Example, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        CutoutRequest cutout = sent.Request;

        if (CutoutRules.ProblemOf(cutout) is { } problem)
            return problem.ToResult();

        string taken = await pictures.TakeInAsync(sent.File, cancellationToken);

        try
        {
            SourcePicture? source = SourcePicture.Of(taken);

            if (SourcePicture.ProblemOf(source) is { } unfit)
                return unfit.ToResult();

            KnownModel model = ModelCatalog.Find(cutout.Model ?? settings.Value.DefaultFor(CutoutRules.PurposeOf(cutout)))!;
            Asked asked = desk.Ask(caller.Name, id, new CutoutTask(cutout, source!), model, taken);

            return asked.Placed is null
                ? asked.Refused!.ToResult()
                : TypedResults.Json(CutoutTask.ReportOf(asked.Placed), ServerJson.Default.CutoutReport, statusCode: asked.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
        }
        finally
        {
            File.Delete(taken);
        }
    }

    private static async Task<IResult> FindAsync(Guid id, string? wait, Caller caller, LineDesk desk, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        PlacedWork? placed = await desk.FindChangedAsync<CutoutTask>(caller.Name, id, limit, cancellationToken);

        return placed is null ? Refusals.NoCutout.ToResult() : TypedResults.Json(CutoutTask.ReportOf(placed), ServerJson.Default.CutoutReport);
    }

    private static IResult Remove(Guid id, Caller caller, LineDesk desk) =>
        desk.TryRemove<CutoutTask>(caller.Name, id) ? TypedResults.NoContent() : Refusals.NoCutout.ToResult();

    private static IResult ReadCutout(Guid id, int number, Caller caller, LineDesk desk, PictureFolders pictures) =>
        Read(id, number, PictureKind.Original, caller, desk, pictures);

    private static IResult ReadMask(Guid id, int number, Caller caller, LineDesk desk, PictureFolders pictures) =>
        Read(id, number, PictureKind.Mask, caller, desk, pictures);

    private static IResult ReadPreview(Guid id, int number, Caller caller, LineDesk desk, PictureFolders pictures) =>
        Read(id, number, PictureKind.Preview, caller, desk, pictures);

    private static IResult Read(Guid id, int number, PictureKind kind, Caller caller, LineDesk desk, PictureFolders pictures)
    {
        if (desk.Find<CutoutTask>(caller.Name, id) is not { } placed)
            return Refusals.NoCutout.ToResult();

        bool isFound = placed.Work.Outcome?.Silhouettes.Any(silhouette => silhouette.Number == number) is true;

        return PictureFolders.ResultOf(isFound ? pictures.Find(id, number, kind) : null, kind) ?? Refusals.NoSilhouette.ToResult();
    }
}
