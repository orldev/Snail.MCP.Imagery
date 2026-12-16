namespace Snail.MCP.Imagery.Adapters.Memory;

/// <summary>What the memory of vectors keeps of one folder, as a file of its own.</summary>
/// <param name="Folder">The folder the pictures lie in.</param>
/// <param name="Model">The model that made the vectors.</param>
/// <param name="Revision">The revision of its weights.</param>
/// <param name="Pictures">The pictures by their names in the folder.</param>
public sealed record RememberedFolder(string Folder, string Model, string Revision, Dictionary<string, RememberedPicture> Pictures);
