using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server;

/// <summary>A refusal with the HTTP status it is answered with.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Reason">The body.</param>
internal sealed record Refused(int Status, ImageryRefusal Reason)
{
    /// <summary>The refusal as an answer of an endpoint.</summary>
    public IResult ToResult() => TypedResults.Json(Reason, ServerJson.Default.ImageryRefusal, statusCode: Status);
}

/// <summary>The refusals more than one part of the server answers with.</summary>
internal static class Refusals
{
    /// <summary>No such drawing for this client; one of another client reads the same.</summary>
    public static Refused NoDrawing { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("There is no such drawing.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound));

    /// <summary>No such picture in the drawing.</summary>
    public static Refused NoPicture { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("The drawing has no such picture.", "Its report lists the pictures it has by number, once it is drawn.", RefusalTypes.NotFound));

    /// <summary>No such cutout for this client; one of another client reads the same.</summary>
    public static Refused NoCutout { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("There is no such cutout.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound));

    /// <summary>No such silhouette in the cutout.</summary>
    public static Refused NoSilhouette { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("The cutout has no such silhouette.", "Its report lists the silhouettes it has by number, once it is cut; a box with nothing in it has none.", RefusalTypes.NotFound));

    /// <summary>No such enlargement for this client; one of another client reads the same.</summary>
    public static Refused NoEnlargement { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("There is no such enlargement.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound));

    /// <summary>The enlargement has no picture.</summary>
    public static Refused NoLargerPicture { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("The enlargement has no picture.", "It has one once its report says it is enlarged.", RefusalTypes.NotFound));

    /// <summary>No such address.</summary>
    public static Refused NoAddress { get; } = new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal("The server has no such address.", "The addresses are /drawings/{id}, /cutouts/{id}, /enlargements/{id}, /models, /models/{name}, /status and /health.", RefusalTypes.Arguments));

    /// <summary>The key is missing or unknown.</summary>
    public static Refused NoKey { get; } = new(
        StatusCodes.Status401Unauthorized,
        new ImageryRefusal("The key is missing or unknown.", "Send the key the server gave this client: Authorization: Bearer <key>.", RefusalTypes.Unauthorized));

    /// <summary>The key is known and may not touch the models.</summary>
    public static Refused NoModelManagement { get; } = new(
        StatusCodes.Status403Forbidden,
        new ImageryRefusal("This key may not install or remove models.", "Use a key whose client has CanManageModels set in the server's settings.", RefusalTypes.Forbidden));

    /// <summary>Something the server did not foresee; its log says what.</summary>
    public static Refused Unforeseen { get; } = new(
        StatusCodes.Status500InternalServerError,
        new ImageryRefusal("The server failed in a way it did not foresee.", "Its log says what happened.", RefusalTypes.Internal));

    /// <summary>No such model, installed or not.</summary>
    public static Refused NoModel(string name) => new(
        StatusCodes.Status404NotFound,
        new ImageryRefusal($"There is no model '{name}'.", $"The server knows: {ModelCatalog.Names}.", RefusalTypes.NotFound));

    /// <summary>A request that cannot be met as it is written.</summary>
    public static Refused Arguments(string error, string? hint = null, int status = StatusCodes.Status400BadRequest) =>
        new(status, new ImageryRefusal(error, hint, RefusalTypes.Arguments));
}
