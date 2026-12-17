using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Enlargements;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/enlargements: sending a picture to make larger, following it, reading the larger one and removing it.</summary>
internal static class EnlargementEndpoints
{
    private const string Example = """{"scale": 2}""";

    /// <summary>An enlargement has one picture, and its address names no number.</summary>
    private const int Only = 1;

    private static readonly WorkAnswers<EnlargementTask, EnlargementReport> Answers = new(Reports.Enlargement, ServerJson.Default.EnlargementReport, Refusals.NoEnlargement, Refusals.NoLargerPicture);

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
        WorkQueue queue,
        IPictureFolders pictures,
        IOptions<ServerSettings> settings,
        CancellationToken cancellationToken)
    {
        (SentPicture<EnlargementRequest>? sent, HttpRefusal? unread) = await SentPictures.ReadAsync(request, ServerJson.Default.EnlargementRequest, Example, cancellationToken);

        if (sent is null)
            return unread!.ToResult();

        EnlargementRequest enlargement = sent.Request;

        if (EnlargementRules.ProblemOf(enlargement) is { } problem)
            return problem.ToResult();

        using UploadedFiles uploaded = new(pictures);
        SourcePicture? source = await uploaded.TakeInAsync(sent.File, cancellationToken);

        if ((SourcePicture.ProblemOf(source) ?? EnlargementRules.ProblemOf(source!, enlargement.Scale)) is { } unfit)
            return unfit.ToResult();

        KnownModel model = BuiltInModels.Find(enlargement.Model ?? settings.Value.DefaultFor(ModelPurpose.Enlarging))!;

        return Answers.Of(queue.Ask(caller.Name, id, new EnlargementTask(enlargement, source!), model, uploaded.Paths));
    }

    private static Task<IResult> FindAsync(Guid id, string? wait, Caller caller, WorkQueue queue, CancellationToken cancellationToken) =>
        Answers.FindAsync(id, wait, caller, queue, cancellationToken);

    private static IResult Remove(Guid id, Caller caller, WorkQueue queue) => Answers.Remove(id, caller, queue);

    private static IResult ReadOriginal(Guid id, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, Only, PictureKind.Original, caller, queue, pictures);

    private static IResult ReadPreview(Guid id, Caller caller, WorkQueue queue, IPictureFolders pictures) =>
        Answers.Read(id, Only, PictureKind.Preview, caller, queue, pictures);
}
