using System.Text.Json;
using Microsoft.AspNetCore.Http.Features;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Reading the words a client sent to be turned into vectors.</summary>
internal static class SentTexts
{
    /// <summary>The largest body: the most texts of the greatest length, every character written as \uXXXX, and room around them.</summary>
    private const long MaxBytes = (EmbeddingLimits.MaxTexts * EmbeddingLimits.MaxTextLength * 6) + (64 * 1024);

    private const string HowToSend = """Send JSON such as {"texts": ["a red dress"]}, or multipart/form-data with a file 'picture' for each picture.""";

    /// <summary>Reads the body as JSON.</summary>
    /// <remarks>The limit is lowered here: the address takes pictures too, and JSON is read into memory whole.</remarks>
    public static async Task<(TextEmbeddingRequest? Sent, HttpRefusal? Refused)> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        if (request.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = MaxBytes;

        try
        {
            TextEmbeddingRequest? sent = await JsonSerializer.DeserializeAsync(request.Body, ServerJson.Default.TextEmbeddingRequest, cancellationToken);

            return sent is null ? (null, HttpRefusal.Arguments("The body is null.", HowToSend)) : (sent, null);
        }
        catch (JsonException failure)
        {
            return (null, HttpRefusal.Arguments($"The body cannot be read: {failure.Message}", HowToSend));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, HttpRefusal.Arguments(failure.Message, $"JSON is at most {MaxBytes} bytes here.", failure.StatusCode));
        }
    }
}
