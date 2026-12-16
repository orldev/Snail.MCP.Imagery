using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http.Metadata;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Pictures;

/// <summary>A picture a client sent in a form, with what to do with it.</summary>
/// <param name="Request">What to do.</param>
/// <param name="File">The picture.</param>
internal sealed record SentPicture<TRequest>(TRequest Request, IFormFile File)
    where TRequest : class, new();

/// <summary>Reading the form such a picture comes in.</summary>
/// <remarks>Read here rather than bound: a body that does not bind is answered with an empty 400, and nobody can act on that.</remarks>
internal static class SentPictures
{
    /// <summary>What the body takes beside the picture: the request and the borders of the parts.</summary>
    private const long MostWordsBytes = 64 * 1024;

    private const string RequestPart = "request";

    private const string PicturePart = "picture";

    private const string HowToSend = "Send multipart/form-data: the file as the part 'picture' and, when there is more to say, JSON as the part 'request'.";

    /// <summary>The largest body of an address that takes such a form.</summary>
    public static IRequestSizeLimitMetadata Limit { get; } = new BodyLimit(ImageryLimits.MostPictureBytes + MostWordsBytes);

    /// <summary>Reads the form; a request that is left out is one with nothing but its defaults.</summary>
    /// <param name="request">What came.</param>
    /// <param name="type">How its part with words is read.</param>
    /// <param name="example">JSON that is such a request, for a refusal.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async Task<(SentPicture<TRequest>? Sent, Refused? Refused)> ReadAsync<TRequest>(
        HttpRequest request,
        JsonTypeInfo<TRequest> type,
        string example,
        CancellationToken cancellationToken)
        where TRequest : class, new()
    {
        if (!request.HasFormContentType)
            return (null, Refusals.Arguments("The body is not a form.", HowToSend));

        try
        {
            IFormCollection form = await request.ReadFormAsync(cancellationToken);

            if (form.Files.GetFile(PicturePart) is not { } file)
                return (null, Refusals.Arguments($"The body has no file '{PicturePart}'.", HowToSend));

            string? words = form[RequestPart];
            TRequest? asked = string.IsNullOrWhiteSpace(words) ? new TRequest() : JsonSerializer.Deserialize(words, type);

            return asked is null
                ? (null, Refusals.Arguments($"The part '{RequestPart}' is null.", $"Leave it out, or send JSON such as {example}."))
                : (new SentPicture<TRequest>(asked, file), null);
        }
        catch (JsonException failure)
        {
            return (null, Refusals.Arguments($"The part '{RequestPart}' cannot be read: {failure.Message}", $"Send JSON such as {example}."));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, Refusals.Arguments(failure.Message, $"The picture is at most {ImageryLimits.MostPictureBytes} bytes.", failure.StatusCode));
        }
        catch (InvalidDataException failure)
        {
            return (null, Refusals.Arguments($"The form cannot be read: {failure.Message}", HowToSend));
        }
    }

    /// <summary>The largest body of one address, in place of the server's own.</summary>
    private sealed record BodyLimit(long? MaxRequestBodySize) : IRequestSizeLimitMetadata;
}
