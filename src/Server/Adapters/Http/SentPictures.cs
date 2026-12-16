using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.AspNetCore.Http.Metadata;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Reading the form such a picture comes in.</summary>
/// <remarks>Read here rather than bound: a body that does not bind is answered with an empty 400, and nobody can act on that.</remarks>
internal static class SentPictures
{
    /// <summary>What the body takes beside the picture: the request and the borders of the parts.</summary>
    private const long MaxWordsBytes = 64 * 1024;

    private const string RequestPart = "request";

    private const string PicturePart = "picture";

    private const string HowToSend = "Send multipart/form-data: the file as the part 'picture' and, when there is more to say, JSON as the part 'request'.";

    /// <summary>The largest body of an address that takes such a form.</summary>
    public static IRequestSizeLimitMetadata Limit { get; } = LimitOf(ImageryLimits.MaxPictureBytes);

    /// <summary>The same for an address that takes <paramref name="bytes"/> of pictures.</summary>
    public static IRequestSizeLimitMetadata LimitOf(long bytes) => new BodyLimit(bytes + MaxWordsBytes);

    /// <summary>Whether the body is made of parts, as it is when it has files.</summary>
    /// <remarks>Not any form: curl -d calls the JSON it sends application/x-www-form-urlencoded.</remarks>
    public static bool IsOfParts(HttpRequest request) =>
        request.ContentType?.StartsWith("multipart/form-data", StringComparison.OrdinalIgnoreCase) is true;

    /// <summary>Reads a form with one picture; a request that is left out is one with nothing but its defaults.</summary>
    /// <param name="request">What came.</param>
    /// <param name="type">How its part with words is read.</param>
    /// <param name="example">JSON that is such a request, for a refusal.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async Task<(SentPicture<TRequest>? Sent, HttpRefusal? Refused)> ReadAsync<TRequest>(
        HttpRequest request,
        JsonTypeInfo<TRequest> type,
        string example,
        CancellationToken cancellationToken)
        where TRequest : class, new()
    {
        (SentBatch<TRequest>? sent, HttpRefusal? refused) = await ReadBatchAsync(request, type, example, ImageryLimits.MaxPictureBytes, cancellationToken);

        return (sent is null ? null : new SentPicture<TRequest>(sent.Request, sent.Files[0]), refused);
    }

    /// <summary>Reads a form with any number of pictures, at least one.</summary>
    /// <param name="request">What came.</param>
    /// <param name="type">How its part with words is read.</param>
    /// <param name="example">JSON that is such a request, for a refusal.</param>
    /// <param name="mostBytes">The most the address takes of pictures, for a refusal.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async Task<(SentBatch<TRequest>? Sent, HttpRefusal? Refused)> ReadBatchAsync<TRequest>(
        HttpRequest request,
        JsonTypeInfo<TRequest> type,
        string example,
        long mostBytes,
        CancellationToken cancellationToken)
        where TRequest : class, new()
    {
        if (!request.HasFormContentType)
            return (null, HttpRefusal.Arguments("The body is not a form.", HowToSend));

        try
        {
            IFormCollection form = await request.ReadFormAsync(cancellationToken);

            IReadOnlyList<IFormFile> files = form.Files.GetFiles(PicturePart);

            if (files.Count == 0)
                return (null, HttpRefusal.Arguments($"The body has no file '{PicturePart}'.", HowToSend));

            string? words = form[RequestPart];
            TRequest? asked = string.IsNullOrWhiteSpace(words) ? new TRequest() : JsonSerializer.Deserialize(words, type);

            return asked is null
                ? (null, HttpRefusal.Arguments($"The part '{RequestPart}' is null.", $"Leave it out, or send JSON such as {example}."))
                : (new SentBatch<TRequest>(asked, files), null);
        }
        catch (JsonException failure)
        {
            return (null, HttpRefusal.Arguments($"The part '{RequestPart}' cannot be read: {failure.Message}", $"Send JSON such as {example}."));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, HttpRefusal.Arguments(failure.Message, $"The pictures of one call are at most {mostBytes} bytes.", failure.StatusCode));
        }
        catch (InvalidDataException failure)
        {
            return (null, HttpRefusal.Arguments($"The form cannot be read: {failure.Message}", HowToSend));
        }
    }

    /// <summary>The largest body of one address, in place of the server's own.</summary>
    private sealed record BodyLimit(long? MaxRequestBodySize) : IRequestSizeLimitMetadata;
}
