namespace Snail.MCP.Imagery.Domain.Models;

/// <summary>What a removal ends with.</summary>
/// <param name="Name">The model the server no longer has.</param>
public sealed record RemovedModel(string Name);
