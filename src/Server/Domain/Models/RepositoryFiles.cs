namespace Snail.Imagery.Server.Domain.Models;

/// <summary>Files of one repository on Hugging Face at one revision.</summary>
/// <param name="Repository">The repository.</param>
/// <param name="Revision">Its revision.</param>
/// <param name="Files">What of it is needed: files, and folders that end with /*.</param>
internal sealed record RepositoryFiles(string Repository, string Revision, IReadOnlyList<string> Files);
