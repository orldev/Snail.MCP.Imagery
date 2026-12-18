using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>What a client sent to be drawn.</summary>
/// <param name="Request">The words, the size and the seeds the client wants.</param>
/// <param name="Photos">The files it came with; none when it is to be drawn from words alone.</param>
/// <remarks>Read here rather than bound: a body that does not bind is answered with an empty 400, and nobody can act on that.</remarks>
internal sealed record SentDrawing(DrawingRequest Request, IReadOnlyList<IFormFile> Photos)
{
    private const string RequestPart = "request";

    private const string PhotoPart = "photo";

    /// <summary>What a form takes beside the photos: the request and the borders of the parts.</summary>
    private const long MaxWordsBytes = 128 * 1024;

    private const string HowToSend = "Send JSON to draw from words, or multipart/form-data to draw from photos: JSON as the part 'request' and each file as a part 'photo'.";

    /// <summary>Reads the body: JSON alone, or a form with photos.</summary>
    public static async Task<(SentDrawing? Sent, HttpRefusal? Refused)> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            return SentPictures.IsOfParts(request) ? await OfFormAsync(request, cancellationToken) : await OfJsonAsync(request, cancellationToken);
        }
        catch (JsonException failure)
        {
            return (null, HttpRefusal.Arguments($"The body is not a drawing: {failure.Message}", "Send what to draw as JSON, at least {\"prompt\": \"…\"}."));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, HttpRefusal.Arguments(failure.Message, $"JSON is at most 128 KB, and a photo in a form {ImageryLimits.MaxPictureBytes} bytes.", failure.StatusCode));
        }
        catch (InvalidDataException failure)
        {
            return (null, HttpRefusal.Arguments($"The form cannot be read: {failure.Message}", HowToSend));
        }
    }

    private static async Task<(SentDrawing? Sent, HttpRefusal? Refused)> OfJsonAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        DrawingRequest? drawing = await JsonSerializer.DeserializeAsync(request.Body, ServerJson.Default.DrawingRequest, cancellationToken);

        return drawing is null ? (null, HttpRefusal.Arguments("The body is null.", HowToSend)) : (new SentDrawing(drawing, []), null);
    }

    /// <remarks>The limit is raised here and not for the address: JSON is read into memory whole, and it stays at the limit of the server.</remarks>
    private static async Task<(SentDrawing? Sent, HttpRefusal? Refused)> OfFormAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = (long)DrawingLimits.MaxPhotos * ImageryLimits.MaxPictureBytes + MaxWordsBytes;

        IFormCollection form = await request.ReadFormAsync(cancellationToken);
        IReadOnlyList<IFormFile> photos = form.Files.GetFiles(PhotoPart);

        if (photos.Count is 0 or > DrawingLimits.MaxPhotos)
            return (null, HttpRefusal.Arguments($"The body has {photos.Count} files '{PhotoPart}'; it has 1 to {DrawingLimits.MaxPhotos}.", HowToSend));

        if (photos.Any(photo => photo.Length > ImageryLimits.MaxPictureBytes))
            return (null, HttpRefusal.Arguments($"A photo is larger than {ImageryLimits.MaxPictureBytes} bytes.", "Send a smaller one.", StatusCodes.Status413PayloadTooLarge));

        string? words = form[RequestPart];
        DrawingRequest? drawing = string.IsNullOrWhiteSpace(words) ? null : JsonSerializer.Deserialize(words, ServerJson.Default.DrawingRequest);

        return drawing is null ? (null, HttpRefusal.Arguments($"The body has no part '{RequestPart}'.", HowToSend)) : (new SentDrawing(drawing, photos), null);
    }
}
