using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Drawings;
using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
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
        WorkQueue queue,
        ModelCatalog catalog,
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentDrawing? sent, HttpRefusal? unread) = await SentDrawing.ReadAsync(request, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        ModelPurpose purpose = sent.Photos.Count > 0 ? ModelPurpose.Editing : ModelPurpose.Drawing;

        if (DrawingRules.ProblemOf(sent.Request, purpose, catalog) is { } problem)
            return problem.ToResult();

        using UploadedFiles uploaded = new(pictures);
        List<SourcePicture> photos = [];

        foreach (IFormFile file in sent.Photos)
        {
            SourcePicture? photo = await uploaded.TakeInAsync(file, cancellationToken);

            if (SourcePicture.ProblemOf(photo, $"Photo {uploaded.Paths.Count}") is { } unfit)
                return unfit.ToResult();

            photos.Add(photo!);
        }

        KnownModel model = catalog.Find(sent.Request.Model ?? settings.Value.DefaultFor(purpose))!;
        DrawingTask task = DrawingTask.Of(sent.Request, photos, model.UsualSteps!.Value);

        return Answers.Of(queue.Ask(caller.Name, id, task, model, uploaded.Paths));
    }

    private static Task<IResult> FindAsync(Guid id, string? wait, Caller caller, WorkQueue queue, CancellationToken cancellationToken) =>
        Answers.FindAsync(id, wait, caller, queue, cancellationToken);

    private static IResult Remove(Guid id, Caller caller, WorkQueue queue) => Answers.Remove(id, caller, queue);

    private static IResult ReadOriginal(Guid id, int number, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Original, caller, queue, pictures);

    private static IResult ReadPreview(Guid id, int number, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Preview, caller, queue, pictures);
}
