using System.Text.Json.Nodes;
using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application;

/// <summary>What goes wrong in a call and between this server and the Imagery server, as answers a model can act on.</summary>
internal static class Refusals
{
    private const string Unreachable = "unreachable";

    private const string NotSaved = "notSaved";

    private const string NothingFound = "nothingFound";

    /// <summary>No server is set.</summary>
    public static AnswerFailure NoServer => Answer.Failed("No Imagery server is set.", ImagerySettings.WhatToSet, "notConfigured");

    /// <summary>A call that cannot be met as it is written.</summary>
    public static AnswerFailure Arguments(string error, string hint) => Answer.Failed(error, hint, ErrorTypes.Arguments);

    /// <summary>Something that is not there by the name the call gives.</summary>
    public static AnswerFailure NotFound(string error, string hint) => Answer.Failed(error, hint, ErrorTypes.NotFound);

    /// <summary>What was made and cannot be written to the disk.</summary>
    public static AnswerFailure Unsaved(string error, string hint) => Answer.Failed(error, hint, NotSaved);

    /// <summary>A picture nothing stands out in.</summary>
    /// <remarks>No file was written, so it is a failure: a caller that goes on to use the file must not take this for a success.</remarks>
    public static AnswerFailure Nothing(string error, string hint) => Answer.Failed(error, hint, NothingFound);

    /// <summary>A file the Imagery server made and no longer has.</summary>
    /// <param name="file">What it is, such as "picture 2 of the drawing …".</param>
    public static AnswerFailure Vanished(string file) =>
        NotFound($"The Imagery server no longer has {file}.", "It was removed there meanwhile, or its keeping time is over: ask for the work again.");

    /// <summary>Whether a failure is one of the Imagery server or of the way to it; a cancellation the caller asked for is not.</summary>
    public static bool IsOf(Exception failure, CancellationToken cancellationToken) =>
        failure is ImageryException or HttpRequestException
        || IsOfWords(failure)
        || (failure is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>Such a failure as an answer: the server's own words when it answered, where to look when it did not.</summary>
    public static AnswerFailure Of(Exception failure) => failure switch
    {
        ImageryException refused => Of(refused.Error),
        ArgumentOutOfRangeException endless => Arguments(
            $"The words of the call are {endless.ActualValue} characters long.",
            $"A prompt has up to {DrawingLimits.MaxPromptLength} characters, and a text to make a vector of up to {EmbeddingLimits.MaxTextLength}."),
        OperationCanceledException => Answer.Failed("The Imagery server did not answer in time.", "Call imagery_diagnose: it says whether the server answers at all.", Unreachable),
        _ => Answer.Failed($"The Imagery server cannot be reached: {failure.Message}", "Check that it runs and that its address is right, then call imagery_diagnose.", Unreachable)
    };

    /// <summary>Whether a failure of this type would meet every other item of a batch too, so that there is no use in going on with them.</summary>
    public static bool IsOfEveryItem(string? type) =>
        type is Unreachable or NotSaved or ErrorTypes.Unauthorized or ErrorTypes.Forbidden or ErrorTypes.NotInstalled or ErrorTypes.NoSpace or ErrorTypes.TooMany;

    /// <summary>A batch nothing came of.</summary>
    /// <param name="count">How many items it had.</param>
    /// <param name="first">The first of them, and why it failed.</param>
    public static AnswerFailure NoneOf(int count, FailedItem first) =>
        Answer.Failed($"None of the {count} is done; {first.Name}: {first.Reason}", "Try one of them alone: its answer says more.", first.Type);

    /// <summary>A refusal of the server as an answer, word for word.</summary>
    public static AnswerFailure Of(ImageryError refusal) => Answer.Failed(refusal.Message, refusal.Hint, refusal.Type);

    /// <summary>The failure with the files already on the disk as its details: they are there, and only the answer can say so.</summary>
    public static AnswerFailure Beside(AnswerFailure failure, IEnumerable<string> files)
    {
        JsonArray saved = [.. files.Select(file => (JsonNode?)JsonValue.Create(file))];

        return saved.Count == 0 ? failure : failure with { Details = new JsonObject { ["saved"] = saved } };
    }

    /// <summary>The files <see cref="Beside"/> named in the details of a failure; none when it named none.</summary>
    public static IReadOnlyList<string> SavedIn(object? details) =>
        details is JsonObject { } named && named["saved"] is JsonArray saved ? [.. saved.Select(file => file!.GetValue<string>())] : [];

    /// <remarks>Words past its own limits the server refuses itself; endless ones the client library does not even send, and says so with an exception.</remarks>
    private static bool IsOfWords(Exception failure) => failure is ArgumentOutOfRangeException { ParamName: "request.Prompt" or "request.Texts" };
}
