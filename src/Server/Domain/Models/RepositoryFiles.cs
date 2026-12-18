namespace Snail.Imagery.Server.Domain.Models;

/// <summary>Files of one repository on Hugging Face at one revision.</summary>
/// <param name="Repository">Its owner and name, as in owner/name.</param>
/// <param name="Revision">The commit the files are taken at, so that a later push changes nothing here.</param>
/// <param name="Files">What of it is needed: files, and folders that end with /*.</param>
internal sealed record RepositoryFiles(string Repository, string Revision, IReadOnlyList<string> Files);
