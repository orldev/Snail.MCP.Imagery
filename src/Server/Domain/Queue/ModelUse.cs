namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>A client's last work with a model.</summary>
/// <param name="Model">The model.</param>
/// <param name="Client">The client.</param>
/// <param name="LastUsedAt">When it was.</param>
internal sealed record ModelUse(string Model, string Client, DateTimeOffset LastUsedAt);
