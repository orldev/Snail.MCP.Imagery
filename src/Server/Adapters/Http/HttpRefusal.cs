using Snail.Imagery.Server.Domain;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>A refusal with the HTTP status it is answered with.</summary>
/// <param name="Status">The status the answer carries, 400 and up.</param>
/// <param name="Reason">What the body of the answer says, and what to do.</param>
internal sealed record HttpRefusal(int Status, ImageryError Reason)
{
    /// <summary>A request that cannot be met as it is written.</summary>
    public static HttpRefusal Arguments(string error, string? hint = null, int status = StatusCodes.Status400BadRequest) =>
        new(status, Refusals.Arguments(error, hint));

    /// <summary>The refusal as an answer of an endpoint.</summary>
    public IResult ToResult() => TypedResults.Json(Reason, ServerJson.Default.ImageryError, statusCode: Status);
}
