using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain;

/// <summary>The refusals more than one part of the server answers with.</summary>
internal static class Refusals
{
    /// <summary>No such drawing for this client; one of another client reads the same.</summary>
    public static ImageryRefusal NoDrawing { get; } = new("There is no such drawing.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound);

    /// <summary>No such picture in the drawing.</summary>
    public static ImageryRefusal NoPicture { get; } = new("The drawing has no such picture.", "Its report lists the pictures it has by number, once it is drawn.", RefusalTypes.NotFound);

    /// <summary>No such cutout for this client; one of another client reads the same.</summary>
    public static ImageryRefusal NoCutout { get; } = new("There is no such cutout.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound);

    /// <summary>No such silhouette in the cutout.</summary>
    public static ImageryRefusal NoSilhouette { get; } = new("The cutout has no such silhouette.", "Its report lists the silhouettes it has by number, once it is cut; a box with nothing in it has none.", RefusalTypes.NotFound);

    /// <summary>No such enlargement for this client; one of another client reads the same.</summary>
    public static ImageryRefusal NoEnlargement { get; } = new("There is no such enlargement.", "It was never asked for, was removed, or its keeping time is over.", RefusalTypes.NotFound);

    /// <summary>The enlargement has no picture.</summary>
    public static ImageryRefusal NoLargerPicture { get; } = new("The enlargement has no picture.", "It has one once its report says it is enlarged.", RefusalTypes.NotFound);

    /// <summary>No such address.</summary>
    public static ImageryRefusal NoAddress { get; } = new("The server has no such address.", "The addresses are /drawings/{id}, /cutouts/{id}, /enlargements/{id}, /embeddings, /models, /models/unlisted, /models/{name}, /status and /health.", RefusalTypes.Arguments);

    /// <summary>The key is missing or unknown.</summary>
    public static ImageryRefusal NoKey { get; } = new("The key is missing or unknown.", "Send the key the server gave this client: Authorization: Bearer <key>.", RefusalTypes.Unauthorized);

    /// <summary>The key is known and may not touch the models.</summary>
    public static ImageryRefusal NoModelManagement { get; } = new("This key may not add, install or remove models.", "Use a key whose client has CanManageModels set in the server's settings.", RefusalTypes.Forbidden);

    /// <summary>A picture whose file begins well and breaks off.</summary>
    public static ImageryRefusal Damaged { get; } = new("The picture is damaged: it cannot be decoded to its end.", "Send a whole PNG, JPEG or WebP file.", RefusalTypes.Arguments);

    /// <summary>Other work has the memory, and what was asked for is not kept.</summary>
    public static ImageryRefusal Busy { get; } = new("The server has no memory to spare for this now.", "Ask again: drawing from photos takes all of it for minutes, and batches go one by one.", RefusalTypes.Busy);

    /// <summary>Something the server did not foresee; its log says what.</summary>
    public static ImageryRefusal Unforeseen { get; } = new("The server failed in a way it did not foresee.", "Its log says what happened.", RefusalTypes.Internal);

    /// <summary>No such model, installed or not.</summary>
    /// <param name="name">The name somebody gave.</param>
    /// <param name="known">The names there are.</param>
    public static ImageryRefusal NoModel(string name, string known) => new($"There is no model '{name}'.", $"The server knows: {known}.", RefusalTypes.NotFound);

    /// <summary>The model is known and its weights are not here.</summary>
    public static ImageryRefusal NotInstalled(string name) =>
        new($"The model '{name}' is not installed on the server.", "Install it first, or name another: /models says which are there.", RefusalTypes.NotInstalled);

    /// <summary>A request that cannot be met as it is written.</summary>
    public static ImageryRefusal Arguments(string error, string? hint = null) => new(error, hint, RefusalTypes.Arguments);
}
