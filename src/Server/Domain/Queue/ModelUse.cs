namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>A client's last work with a model.</summary>
/// <param name="Model">The name of the model the work was done with.</param>
/// <param name="Client">The name the settings give the client that asked for it.</param>
/// <param name="LastUsedAt">When that work ended.</param>
internal sealed record ModelUse(string Model, string Client, DateTimeOffset LastUsedAt);
