namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A file of a repository on Hugging Face.</summary>
/// <param name="Path">Its path in the repository.</param>
/// <param name="Content">What its contents are told by: files with the same contents share it, and lie in the cache once.</param>
/// <param name="Bytes">How many bytes the download takes.</param>
internal sealed record HubFile(string Path, string Content, long Bytes);
