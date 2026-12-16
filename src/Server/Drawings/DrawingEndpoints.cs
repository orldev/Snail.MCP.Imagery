using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Access;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Drawings;

/// <summary>/drawings: asking for a drawing, following it, reading its pictures and removing it.</summary>
internal static class DrawingEndpoints
{
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of drawings.</summary>
        public IEndpointRouteBuilder MapDrawings()
        {
            endpoints.MapPut("/drawings/{id:guid}", AskAsync);
            endpoints.MapGet("/drawings/{id:guid}", FindAsync);
            endpoints.MapDelete("/drawings/{id:guid}", Remove);
            endpoints.MapGet("/drawings/{id:guid}/pictures/{number:int}", ReadOriginal);
            endpoints.MapGet("/drawings/{id:guid}/pictures/{number:int}/preview", ReadPreview);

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
        (SentDrawing? sent, Refused? unread) = await SentDrawing.ReadAsync(request, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        ModelPurpose purpose = sent.Photos.Count > 0 ? ModelPurpose.Editing : ModelPurpose.Drawing;

        if (DrawingRules.ProblemOf(sent.Request, purpose) is { } problem)
            return problem.ToResult();

        KnownModel model = ModelCatalog.Find(sent.Request.Model ?? settings.Value.DefaultFor(purpose))!;
        List<string> taken = [];

        try
        {
            List<SourcePicture> photos = [];

            foreach (IFormFile file in sent.Photos)
            {
                taken.Add(await pictures.TakeInAsync(file, cancellationToken));
                SourcePicture? photo = SourcePicture.Of(taken[^1]);

                if (SourcePicture.ProblemOf(photo, $"Photo {taken.Count}") is { } unfit)
                    return unfit.ToResult();

                photos.Add(photo!);
            }

            Asked asked = desk.Ask(caller.Name, id, DrawingTask.Of(sent.Request, photos, model.Drawing!), model, taken);

            return asked.Placed is null
                ? asked.Refused!.ToResult()
                : TypedResults.Json(DrawingTask.ReportOf(asked.Placed), ServerJson.Default.DrawingReport, statusCode: asked.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
        }
        finally
        {
            taken.ForEach(File.Delete);
        }
    }

    private static async Task<IResult> FindAsync(Guid id, string? wait, Caller caller, LineDesk desk, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        PlacedWork? placed = await desk.FindChangedAsync<DrawingTask>(caller.Name, id, limit, cancellationToken);

        return placed is null ? Refusals.NoDrawing.ToResult() : TypedResults.Json(DrawingTask.ReportOf(placed), ServerJson.Default.DrawingReport);
    }

    private static IResult Remove(Guid id, Caller caller, LineDesk desk) =>
        desk.TryRemove<DrawingTask>(caller.Name, id) ? TypedResults.NoContent() : Refusals.NoDrawing.ToResult();

    private static IResult ReadOriginal(Guid id, int number, Caller caller, LineDesk desk, PictureFolders pictures) =>
        Read(id, number, PictureKind.Original, caller, desk, pictures);

    private static IResult ReadPreview(Guid id, int number, Caller caller, LineDesk desk, PictureFolders pictures) =>
        Read(id, number, PictureKind.Preview, caller, desk, pictures);

    /// <remarks>The outcome decides and not the disk: a file half taken in is not a picture yet.</remarks>
    private static IResult Read(Guid id, int number, PictureKind kind, Caller caller, LineDesk desk, PictureFolders pictures)
    {
        if (desk.Find<DrawingTask>(caller.Name, id) is not { } placed)
            return Refusals.NoDrawing.ToResult();

        bool isDrawn = placed.Work.Outcome?.Pictures.Any(picture => picture.Number == number) is true;

        return PictureFolders.ResultOf(isDrawn ? pictures.Find(id, number, kind) : null, kind) ?? Refusals.NoPicture.ToResult();
    }
}
