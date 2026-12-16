using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Pictures;

/// <summary>The pictures a call names one by one or by the folders they lie in.</summary>
internal static class PictureSet
{
    /// <summary>The most pictures of one call.</summary>
    /// <remarks>Every new one of them travels to the Imagery server: a folder named by mistake must not send a whole disk.</remarks>
    public const int MostPictures = 5000;

    private static readonly IReadOnlyList<string> Extensions = [".png", ".jpg", ".jpeg", ".webp"];

    /// <remarks>Links are passed by: one that leads back up makes a folder without an end.</remarks>
    private static readonly EnumerationOptions Plain = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
    };

    /// <summary>The files of <paramref name="paths"/>, each once and in the order of their names; a folder gives every picture in it and below.</summary>
    /// <param name="paths">Files and folders of this machine.</param>
    /// <param name="excluded">A file that is left out; none when null.</param>
    /// <param name="cancellationToken">Stops the looking, which takes long in a deep folder.</param>
    public static Answer<IReadOnlyList<string>> Of(IReadOnlyList<string> paths, string? excluded, CancellationToken cancellationToken)
    {
        if (paths.FirstOrDefault(path => !Path.IsPathFullyQualified(path) || !Path.Exists(path)) is { } missing)
            return Refused($"pictures names '{missing}'; each is the absolute path of a file or a folder on this machine.", "Send paths that are there.");

        HashSet<string> files = [];

        foreach (string file in paths.SelectMany(path => FilesOf(path, cancellationToken)))
        {
            if (file != excluded)
                files.Add(file);

            if (files.Count > MostPictures)
                return Refused($"pictures names more than {MostPictures} pictures.", "Name fewer, or the folders below one at a time.");
        }

        if (files.Count == 0)
            return Refused("There is no PNG, JPEG or WebP picture in what pictures names.", "Name pictures or a folder that holds some.");

        return Answer.Ok<IReadOnlyList<string>>([.. files.Order(StringComparer.Ordinal)]);
    }

    private static IEnumerable<string> FilesOf(string path, CancellationToken cancellationToken)
    {
        string full = Path.GetFullPath(path);

        if (!Directory.Exists(full))
        {
            yield return full;

            yield break;
        }

        foreach (string file in Directory.EnumerateFiles(full, "*", Plain))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (Extensions.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                yield return file;
        }
    }

    private static AnswerFailure Refused(string error, string hint) => Answer.Failed(error, hint, RefusalTypes.Arguments);
}
