using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain;

/// <summary>The refusals more than one part of the server answers with.</summary>
internal static class Refusals
{
    /// <summary>No such drawing for this client; one of another client reads the same.</summary>
    public static ImageryError NoDrawing { get; } = new("There is no such drawing.", "It was never asked for, was removed, or its keeping time is over.", ErrorTypes.NotFound);

    /// <summary>No such picture in the drawing.</summary>
    public static ImageryError NoPicture { get; } = new("The drawing has no such picture.", "Its report lists the pictures it has by number, once it is drawn.", ErrorTypes.NotFound);

    /// <summary>No such cutout for this client; one of another client reads the same.</summary>
    public static ImageryError NoCutout { get; } = new("There is no such cutout.", "It was never asked for, was removed, or its keeping time is over.", ErrorTypes.NotFound);

    /// <summary>No such silhouette in the cutout.</summary>
    public static ImageryError NoSilhouette { get; } = new("The cutout has no such silhouette.", "Its report lists the silhouettes it has by number, once it is cut; a box with nothing in it has none.", ErrorTypes.NotFound);

    /// <summary>No such enlargement for this client; one of another client reads the same.</summary>
    public static ImageryError NoEnlargement { get; } = new("There is no such enlargement.", "It was never asked for, was removed, or its keeping time is over.", ErrorTypes.NotFound);

    /// <summary>The enlargement has no picture.</summary>
    public static ImageryError NoLargerPicture { get; } = new("The enlargement has no picture.", "It has one once its report says it is enlarged.", ErrorTypes.NotFound);

    /// <summary>No such address.</summary>
    public static ImageryError NoAddress { get; } = new("The server has no such address.", "The addresses are /drawings/{id}, /cutouts/{id}, /enlargements/{id}, /embeddings, /models, /models/unlisted, /models/{name}, /status and /health.", ErrorTypes.Arguments);

    /// <summary>The key is missing or unknown.</summary>
    public static ImageryError NoKey { get; } = new("The key is missing or unknown.", "Send the key the server gave this client: Authorization: Bearer <key>.", ErrorTypes.Unauthorized);

    /// <summary>The key is known and may not touch the models.</summary>
    public static ImageryError NoModelManagement { get; } = new("This key may not add, install or remove models.", "Use a key whose client has CanManageModels set in the server's settings.", ErrorTypes.Forbidden);

    /// <summary>A picture whose file begins well and breaks off.</summary>
    public static ImageryError Damaged { get; } = new("The picture is damaged: it cannot be decoded to its end.", "Send a whole PNG, JPEG or WebP file.", ErrorTypes.Arguments);

    /// <summary>Other work has the memory, and what was asked for is not kept.</summary>
    public static ImageryError Busy { get; } = new("The server has no memory to spare for this now.", "Ask again: drawing from photos takes all of it for minutes, and batches go one by one.", ErrorTypes.Busy);

    /// <summary>Something the server did not foresee; its log says what.</summary>
    public static ImageryError Unforeseen { get; } = new("The server failed in a way it did not foresee.", "Its log says what happened.", ErrorTypes.Internal);

    /// <summary>No such model, installed or not.</summary>
    /// <param name="name">The name somebody gave.</param>
    /// <param name="known">The names there are.</param>
    public static ImageryError NoModel(string name, string known) => new($"There is no model '{name}'.", $"The server knows: {known}.", ErrorTypes.NotFound);

    /// <summary>The model is known and its weights are not here.</summary>
    public static ImageryError NotInstalled(string name) =>
        new($"The model '{name}' is not installed on the server.", "Install it first, or name another: /models says which are there.", ErrorTypes.NotInstalled);

    /// <summary>A request that cannot be met as it is written.</summary>
    public static ImageryError Arguments(string error, string? hint = null) => new(error, hint, ErrorTypes.Arguments);
}
