using System.Text.Json;
using Microsoft.AspNetCore.Http.Metadata;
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
    /// <summary>What the body takes beside the picture: the request and the borders of the parts.</summary>
    private const long MostWordsBytes = 64 * 1024;

    private const string RequestPart = "request";

    private const string PicturePart = "picture";

    private const string HowToSend = "Send multipart/form-data: the file as the part 'picture' and, when there is more to say, JSON as the part 'request'.";

    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of cutouts.</summary>
        public IEndpointRouteBuilder MapCutouts()
        {
            endpoints.MapPut("/cutouts/{id:guid}", AskAsync).WithMetadata(new BodyLimit(CutoutLimits.MostBytes + MostWordsBytes));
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
        (CutoutRequest? cutout, IFormFile? file, Refused? unread) = await PartsOfAsync(request, cancellationToken);

        if (cutout is null || file is null)
            return unread!.ToResult();

        if (CutoutRules.ProblemOf(cutout) is { } problem)
            return problem.ToResult();

        string taken = await pictures.TakeInAsync(file, cancellationToken);

        try
        {
            SourcePicture? source = SourcePicture.Of(taken);

            if (CutoutRules.ProblemOf(source) is { } unfit)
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

    /// <remarks>Read here rather than bound: a body that does not bind is answered with an empty 400, and nobody can act on that.</remarks>
    private static async Task<(CutoutRequest? Request, IFormFile? File, Refused? Refused)> PartsOfAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (!request.HasFormContentType)
            return (null, null, Refusals.Arguments("The body is not a form.", HowToSend));

        try
        {
            IFormCollection form = await request.ReadFormAsync(cancellationToken);

            if (form.Files.GetFile(PicturePart) is not { } file)
                return (null, null, Refusals.Arguments($"The body has no file '{PicturePart}'.", HowToSend));

            string? words = form[RequestPart];
            CutoutRequest? cutout = string.IsNullOrWhiteSpace(words) ? new CutoutRequest() : JsonSerializer.Deserialize(words, ServerJson.Default.CutoutRequest);

            return cutout is null
                ? (null, null, Refusals.Arguments($"The part '{RequestPart}' is null.", "Leave it out to cut out the subject of the picture."))
                : (cutout, file, null);
        }
        catch (JsonException failure)
        {
            return (null, null, Refusals.Arguments($"The part '{RequestPart}' is not a cutout: {failure.Message}", "Send JSON such as {\"boxes\": [{\"left\": 0.1, \"top\": 0.2, \"right\": 0.5, \"bottom\": 0.6}]}."));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, null, Refusals.Arguments(failure.Message, $"The picture is at most {CutoutLimits.MostBytes} bytes.", failure.StatusCode));
        }
        catch (InvalidDataException failure)
        {
            return (null, null, Refusals.Arguments($"The form cannot be read: {failure.Message}", HowToSend));
        }
    }

    /// <summary>The largest body of one address, in place of the server's own.</summary>
    private sealed record BodyLimit(long? MaxRequestBodySize) : IRequestSizeLimitMetadata;
}
