using System.Net;
using System.Text.Json;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.HuggingFace;

/// <summary>What huggingface.co says of models, asked without an account.</summary>
internal sealed class HuggingFaceApi(HttpClient http) : IModelHub
{
    /// <summary>Where the hub answers, the API and the downloads alike.</summary>
    public static readonly Uri Address = new("https://huggingface.co/");

    /// <summary>How long one answer may take.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    /// <inheritdoc/>
    public async Task<(HubModel? Model, ImageryError? Refusal)> FindAsync(string repository, string? revision, CancellationToken cancellationToken)
    {
        string address = revision is null ? $"api/models/{repository}" : $"api/models/{repository}/revision/{revision}";

        try
        {
            using HttpResponseMessage answer = await http.GetAsync(new Uri($"{address}?blobs=true", UriKind.Relative), cancellationToken);

            if (answer.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return (null, new ImageryError($"Hugging Face has no open model '{repository}'.", "Check its name on huggingface.co: it is owner/name.", ErrorTypes.NotFound));

            answer.EnsureSuccessStatusCode();
            await using Stream body = await answer.Content.ReadAsStreamAsync(cancellationToken);
            using JsonDocument said = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);

            return (ModelOf(said.RootElement), null);
        }
        catch (Exception failure) when (IsSilence(failure) && !cancellationToken.IsCancellationRequested)
        {
            return (null, new ImageryError($"Hugging Face did not say what '{repository}' is: {failure.Message}", "Check that the server reaches huggingface.co, then ask again.", ErrorTypes.Engine));
        }
    }

    private static bool IsSilence(Exception failure) =>
        failure is HttpRequestException or OperationCanceledException or IOException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException;

    private static HubModel ModelOf(JsonElement said)
    {
        JsonElement card = said.TryGetProperty("cardData", out JsonElement data) && data.ValueKind == JsonValueKind.Object ? data : default;
        bool isGated = said.TryGetProperty("gated", out JsonElement gated) && gated.ValueKind != JsonValueKind.False;
        HubModel model = new(
            said.GetProperty("id").GetString()!,
            said.GetProperty("sha").GetString()!,
            WordsOf(card, "license") is [string license] ? license : null,
            isGated,
            WordsOf(card, "base_model"),
            WordsOf(said, "tags"),
            [.. said.GetProperty("siblings").EnumerateArray().Select(FileOf)]);

        return model;
    }

    private static HubFile FileOf(JsonElement file) =>
        new(file.GetProperty("rfilename").GetString()!, file.GetProperty("blobId").GetString()!, file.GetProperty("size").GetInt64());

    /// <remarks>The owner of a model writes its page by hand: one word or a list of them.</remarks>
    private static IReadOnlyList<string> WordsOf(JsonElement page, string name)
    {
        if (page.ValueKind != JsonValueKind.Object || !page.TryGetProperty(name, out JsonElement value))
            return [];

        return value.ValueKind switch
        {
            JsonValueKind.String => [value.GetString()!],
            JsonValueKind.Array => [.. value.EnumerateArray().Where(word => word.ValueKind == JsonValueKind.String).Select(word => word.GetString()!)],
            _ => []
        };
    }
}
