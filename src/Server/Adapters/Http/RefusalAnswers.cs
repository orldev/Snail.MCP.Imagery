using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>How a refusal is answered over HTTP when nothing but its type decides the status.</summary>
internal static class RefusalAnswers
{
    extension(ImageryRefusal refusal)
    {
        /// <summary>The refusal as an answer of an endpoint.</summary>
        public IResult ToResult() => new HttpRefusal(StatusOf(refusal.Type), refusal).ToResult();
    }

    private static int StatusOf(string type) => type switch
    {
        RefusalTypes.Arguments => StatusCodes.Status400BadRequest,
        RefusalTypes.Unauthorized => StatusCodes.Status401Unauthorized,
        RefusalTypes.Forbidden => StatusCodes.Status403Forbidden,
        RefusalTypes.NotFound => StatusCodes.Status404NotFound,
        RefusalTypes.Conflict or RefusalTypes.InUse or RefusalTypes.NotInstalled => StatusCodes.Status409Conflict,
        RefusalTypes.License => StatusCodes.Status422UnprocessableEntity,
        RefusalTypes.TooMany => StatusCodes.Status429TooManyRequests,
        RefusalTypes.Busy => StatusCodes.Status503ServiceUnavailable,
        RefusalTypes.NoSpace => StatusCodes.Status507InsufficientStorage,
        _ => StatusCodes.Status500InternalServerError
    };
}
