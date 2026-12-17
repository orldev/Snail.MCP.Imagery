using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Cutouts;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Cutouts;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/cutouts: sending a picture to cut out of, following it, reading its silhouettes and removing it.</summary>
internal static class CutoutEndpoints
{
    private const string Example = """{"boxes": [{"left": 0.1, "top": 0.2, "right": 0.5, "bottom": 0.6}]}""";

    private static readonly WorkAnswers<CutoutTask, CutoutReport> Answers = new(Reports.Cutout, ServerJson.Default.CutoutReport, Refusals.NoCutout, Refusals.NoSilhouette);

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
        WorkQueue queue,
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentPicture<CutoutRequest>? sent, HttpRefusal? unread) = await SentPictures.ReadAsync(request, ServerJson.Default.CutoutRequest, Example, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        CutoutRequest cutout = sent.Request;

        if (CutoutRules.ProblemOf(cutout) is { } problem)
            return problem.ToResult();

        using UploadedFiles uploaded = new(pictures);
        SourcePicture? source = await uploaded.TakeInAsync(sent.File, cancellationToken);

        if (SourcePicture.ProblemOf(source) is { } unfit)
            return unfit.ToResult();

        KnownModel model = BuiltInModels.Find(cutout.Model ?? settings.Value.DefaultFor(CutoutRules.PurposeOf(cutout)))!;

        return Answers.Of(queue.Ask(caller.Name, id, new CutoutTask(cutout, source!), model, uploaded.Paths));
    }

    private static Task<IResult> FindAsync(Guid id, string? wait, Caller caller, WorkQueue queue, CancellationToken cancellationToken) =>
        Answers.FindAsync(id, wait, caller, queue, cancellationToken);

    private static IResult Remove(Guid id, Caller caller, WorkQueue queue) => Answers.Remove(id, caller, queue);

    private static IResult ReadCutout(Guid id, int number, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Original, caller, queue, pictures);

    private static IResult ReadMask(Guid id, int number, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Mask, caller, queue, pictures);

    private static IResult ReadPreview(Guid id, int number, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, number, PictureKind.Preview, caller, queue, pictures);
}
