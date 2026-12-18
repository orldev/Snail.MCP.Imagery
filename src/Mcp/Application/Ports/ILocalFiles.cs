using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Application.Ports;

/// <summary>The files of this machine: the pictures a call names, and the new ones it ends with.</summary>
public interface ILocalFiles
{
    /// <summary>Why a picture cannot be sent; null when it can.</summary>
    /// <param name="name">The parameter that names it.</param>
    /// <param name="picture">The path the call gave, absolute or not.</param>
    AnswerFailure? ProblemOfPicture(string name, string picture);

    /// <summary>Why nothing can be saved as <paramref name="file"/>; null when it can.</summary>
    /// <remarks>Asked before the work and not after minutes of it: the folder is made, and tried with an empty file.</remarks>
    /// <param name="file">The path the call gave, absolute or not.</param>
    /// <param name="extension">What it has to end with.</param>
    AnswerFailure? ProblemOfPlace(string file, string extension);

    /// <summary>The pictures of <paramref name="paths"/>, each once and in the order of their names; a folder gives every picture in it and below.</summary>
    /// <param name="paths">Files and folders.</param>
    /// <param name="excluded">A file that is left out; none when null.</param>
    /// <param name="cancellationToken">Stops the looking, which takes long in a deep folder.</param>
    Answer<IReadOnlyList<string>> Find(IReadOnlyList<string> paths, string? excluded, CancellationToken cancellationToken);

    /// <summary>Why nothing can be saved in <paramref name="folder"/>; null when it can.</summary>
    /// <remarks>Asked before the work as well: the folder is made, and tried with an empty file.</remarks>
    AnswerFailure? ProblemOfFolder(string folder);

    /// <summary>The pictures of <paramref name="paths"/> with the place of the result of each in <paramref name="folder"/>, which keeps the folders below a named one.</summary>
    /// <remarks>What lies in <paramref name="folder"/> already is left out when it is below a named folder: those are results and not pictures of the batch.</remarks>
    /// <param name="paths">Files and folders.</param>
    /// <param name="folder">Where the results go.</param>
    /// <param name="cancellationToken">Stops the looking, which takes long in a deep folder.</param>
    Answer<IReadOnlyList<PlacedPicture>> Place(IReadOnlyList<string> paths, string folder, CancellationToken cancellationToken);

    /// <summary>The version of <paramref name="file"/> as it stands; null when there is no such file.</summary>
    FileVersion? VersionOf(string file);

    /// <summary>The bytes of a picture, or why it cannot be read.</summary>
    Task<Answer<ReadOnlyMemory<byte>>> ReadAsync(string picture, CancellationToken cancellationToken);

    /// <summary>Writes bytes to <paramref name="file"/>, or to the next free name when it is taken; answers with the path.</summary>
    Task<Answer<string>> SaveAsync(string file, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken);

    /// <summary>Writes vectors as a JSON file the same way.</summary>
    Task<Answer<string>> SaveAsync(string file, VectorFile vectors, CancellationToken cancellationToken);
}
