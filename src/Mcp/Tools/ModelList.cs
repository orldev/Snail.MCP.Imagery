using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The models of the server.</summary>
/// <param name="Models">All of them, installed or not.</param>
public sealed record ModelList(IReadOnlyList<ImageryModel> Models);
