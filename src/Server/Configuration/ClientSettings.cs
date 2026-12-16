namespace Snail.Imagery.Server.Configuration;

/// <summary>One client of the server.</summary>
internal sealed class ClientSettings
{
    /// <summary>Its name, as the queue and the models show it.</summary>
    public string Name { get; set; } = "";

    /// <summary>The SHA-256 of its key, 64 hex digits: the settings never hold the key itself.</summary>
    public string KeyHash { get; set; } = "";

    /// <summary>Whether it may download and delete models.</summary>
    public bool CanManageModels { get; set; }
}
