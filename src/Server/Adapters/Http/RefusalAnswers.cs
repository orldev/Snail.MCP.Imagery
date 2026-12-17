using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>How a refusal is answered over HTTP when nothing but its type decides the status.</summary>
internal static class RefusalAnswers
{
    extension(ImageryError refusal)
    {
        /// <summary>The refusal as an answer of an endpoint.</summary>
        public IResult ToResult() => new HttpRefusal(StatusOf(refusal.Type), refusal).ToResult();
    }

    private static int StatusOf(string type) => type switch
    {
        ErrorTypes.Arguments => StatusCodes.Status400BadRequest,
        ErrorTypes.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorTypes.Forbidden => StatusCodes.Status403Forbidden,
        ErrorTypes.NotFound => StatusCodes.Status404NotFound,
        ErrorTypes.Conflict or ErrorTypes.InUse or ErrorTypes.NotInstalled => StatusCodes.Status409Conflict,
        ErrorTypes.License => StatusCodes.Status422UnprocessableEntity,
        ErrorTypes.TooMany => StatusCodes.Status429TooManyRequests,
        ErrorTypes.Busy => StatusCodes.Status503ServiceUnavailable,
        ErrorTypes.NoSpace => StatusCodes.Status507InsufficientStorage,
        _ => StatusCodes.Status500InternalServerError
    };
}
