using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Drawings;
using Snail.Imagery.Server.Application.Line;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/drawings: asking for a drawing, following it, reading its pictures and removing it.</summary>
internal static class DrawingEndpoints
{
    private static readonly WorkAnswers<DrawingTask, DrawingReport> Answers = new(Reports.Drawing, ServerJson.Default.DrawingReport, Refusals.NoDrawing, Refusals.NoPicture);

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
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentDrawing? sent, Refused? unread) = await SentDrawing.ReadAsync(request, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        ModelPurpose purpose = sent.Photos.Count > 0 ? ModelPurpose.Editing : ModelPurpose.Drawing;

        if (DrawingRules.ProblemOf(sent.Request, purpose) is { } problem)
            return problem.ToResult();

        using TakenFiles taken = new(pictures);
        List<SourcePicture> photos = [];

        foreach (IFormFile file in sent.Photos)
        {
            SourcePicture? photo = await taken.TakeInAsync(file, cancellationToken);

            if (SourcePicture.ProblemOf(photo, $"Photo {taken.Paths.Count}") is { } unfit)
                return unfit.ToResult();

            photos.Add(photo!);
        }

        KnownModel model = ModelCatalog.Find(sent.Request.Model ?? settings.Value.DefaultFor(purpose))!;
        DrawingTask task = DrawingTask.Of(sent.Request, photos, model.UsualSteps!.Value);

        return Answers.Of(desk.Ask(caller.Name, id, task, model, taken.Paths));
    }

    private static Task<IResult> FindAsync(Guid id, string? wait, Caller caller, LineDesk desk, CancellationToken cancellationToken) =>
        Answers.FindAsync(id, wait, caller, desk, cancellationToken);

    private static IResult Remove(Guid id, Caller caller, LineDesk desk) => Answers.Remove(id, caller, desk);

    private static IResult ReadOriginal(Guid id, int number, Caller caller, LineDesk desk, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Original, caller, desk, pictures);

    private static IResult ReadPreview(Guid id, int number, Caller caller, LineDesk desk, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Preview, caller, desk, pictures);
}
