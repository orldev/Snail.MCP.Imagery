using Snail.Imagery.Server.Application.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>The refusals of the HTTP side alone: its addresses and the key a request carries.</summary>
internal static class HttpRefusals
{
    /// <summary>No such address.</summary>
    public static ImageryError NoAddress { get; } = new(
        "The server has no such address.",
        $"The addresses are /drawings/{{id}}, /cutouts/{{id}}, /enlargements/{{id}}, /embeddings, /models, /models/{ModelRegistry.UnlistedName}, /models/{{name}}, /status and /health.",
        ErrorTypes.Arguments);

    /// <summary>The key is missing or unknown.</summary>
    public static ImageryError NoKey { get; } = new("The key is missing or unknown.", "Send the key the server gave this client: Authorization: Bearer <key>.", ErrorTypes.Unauthorized);

    /// <summary>The key is known and may not touch the models.</summary>
    public static ImageryError NoModelManagement { get; } = new("This key may not add, install or remove models.", "Use a key whose client has CanManageModels set in the server's settings.", ErrorTypes.Forbidden);
}
