using System.Text.Json;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Reading which model a client sent to be put on the list.</summary>
internal static class SentAddition
{
    private const string HowToSend = """Send JSON such as {"repository": "Tongyi-MAI/Z-Image"}.""";

    /// <summary>Reads the body as JSON.</summary>
    public static async Task<(ModelAddition? Sent, HttpRefusal? Refused)> ReadAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        try
        {
            ModelAddition? sent = await JsonSerializer.DeserializeAsync(request.Body, ServerJson.Default.ModelAddition, cancellationToken);

            return sent is null ? (null, HttpRefusal.Arguments("The body is null.", HowToSend)) : (sent, null);
        }
        catch (JsonException failure)
        {
            return (null, HttpRefusal.Arguments($"The body cannot be read: {failure.Message}", HowToSend));
        }
        catch (BadHttpRequestException failure)
        {
            return (null, HttpRefusal.Arguments(failure.Message, HowToSend, failure.StatusCode));
        }
    }
}
