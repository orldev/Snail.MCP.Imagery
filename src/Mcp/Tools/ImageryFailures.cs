using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>What goes wrong between this server and the Imagery server, as answers a model can act on.</summary>
internal static class ImageryFailures
{
    /// <summary>No server is set.</summary>
    public static AnswerFailure NotConfigured => Answer.Failed("No Imagery server is set.", ImagerySettings.WhatToSet, "notConfigured");

    /// <summary>Whether a failure is one of the Imagery server or of the way to it; a cancellation the caller asked for is not.</summary>
    public static bool IsOf(Exception failure, CancellationToken cancellationToken) =>
        failure is ImageryException or HttpRequestException
        || (failure is OperationCanceledException && !cancellationToken.IsCancellationRequested);

    /// <summary>Such a failure as an answer: the server's own words when it answered, where to look when it did not.</summary>
    public static AnswerFailure Of(Exception failure) => failure switch
    {
        ImageryException refused => Of(refused.Refusal),
        OperationCanceledException => Answer.Failed("The Imagery server did not answer in time.", "Call imagery_diagnose: it says whether the server answers at all.", "unreachable"),
        _ => Answer.Failed($"The Imagery server cannot be reached: {failure.Message}", "Check that it runs and that its address is right, then call imagery_diagnose.", "unreachable")
    };

    /// <summary>A refusal of the server as an answer, word for word.</summary>
    public static AnswerFailure Of(ImageryRefusal refusal) => Answer.Failed(refusal.Error, refusal.Hint, refusal.Type);
}
