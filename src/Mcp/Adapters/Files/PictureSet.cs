using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Batches;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Adapters.Files;

/// <summary>The pictures a call names one by one or by the folders they lie in.</summary>
internal static class PictureSet
{
    /// <summary>The most pictures of one call.</summary>
    /// <remarks>Every new one of them travels to the Imagery server: a folder named by mistake must not send a whole disk.</remarks>
    public const int MaxPictures = 5000;

    /// <remarks>The disks of a Mac and of Windows take two spellings of one name for one file, unless made otherwise.</remarks>
    private static readonly StringComparer Names = OperatingSystem.IsMacOS() || OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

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
        if (ProblemOf(paths) is { } problem)
            return problem;

        HashSet<string> files = new(Names);

        foreach (string file in paths.SelectMany(path => FilesOf(path, cancellationToken)))
        {
            if (!Names.Equals(file, excluded))
                files.Add(file);

            if (files.Count > MaxPictures)
                return MoreThan(MaxPictures);
        }

        return files.Count == 0 ? None : Answer.Ok<IReadOnlyList<string>>([.. files.Order(StringComparer.Ordinal)]);
    }

    /// <summary>The pictures of <paramref name="paths"/>, each once, with the place of its result in <paramref name="folder"/>.</summary>
    /// <param name="paths">Files and folders of this machine.</param>
    /// <param name="folder">Where the results go; the folders below a named one are kept in it.</param>
    /// <param name="cancellationToken">Stops the looking, which takes long in a deep folder.</param>
    public static Answer<IReadOnlyList<PlacedPicture>> Placed(IReadOnlyList<string> paths, string folder, CancellationToken cancellationToken)
    {
        if (ProblemOf(paths) is { } problem)
            return problem;

        string place = Path.GetFullPath(folder);
        IReadOnlyList<string> full = [.. paths.Select(Path.GetFullPath)];

        if (full.Any(path => Path.GetRelativePath(RootOf(path), place) == "."))
            return Refusals.Arguments($"folder is '{folder}', where the pictures lie: the next call would take the results for pictures.", "Name another folder, one below it is fine.");

        Dictionary<string, PlacedPicture> placed = [];

        foreach (string path in full)
        {
            string root = RootOf(path);
            bool holdsResults = Directory.Exists(path) && IsBelow(root, place);

            foreach (string file in FilesOf(path, cancellationToken))
            {
                bool isResult = holdsResults && IsBelow(place, file);

                if (!isResult)
                    placed.TryAdd(file, new PlacedPicture(file, Path.Combine(place, Path.ChangeExtension(Path.GetRelativePath(root, file), PictureFile.Extension))));

                if (placed.Count > BatchLimits.MaxPictures)
                    return MoreThan(BatchLimits.MaxPictures);
            }
        }

        return placed.Count == 0 ? None : Answer.Ok<IReadOnlyList<PlacedPicture>>([.. placed.Values.OrderBy(picture => picture.Picture, StringComparer.Ordinal)]);
    }

    private static AnswerFailure None => Refusals.Arguments("There is no PNG, JPEG or WebP picture in what pictures names.", "Name pictures or a folder that holds some.");

    private static AnswerFailure MoreThan(int most) => Refusals.Arguments($"pictures names more than {most} pictures.", "Name fewer, or the folders below one at a time.");

    private static AnswerFailure? ProblemOf(IReadOnlyList<string> paths) =>
        paths.FirstOrDefault(path => !Path.IsPathFullyQualified(path) || !Path.Exists(path)) is { } missing
            ? Refusals.Arguments($"pictures names '{missing}'; each is the absolute path of a file or a folder on this machine.", "Send paths that are there.")
            : null;

    /// <summary>The folder a named path gives its pictures from: itself, or the folder of a file.</summary>
    private static string RootOf(string path) => Directory.Exists(path) ? path : Path.GetDirectoryName(path)!;

    /// <remarks>A folder is below itself.</remarks>
    private static bool IsBelow(string folder, string file)
    {
        string relative = Path.GetRelativePath(folder, file);

        return !Path.IsPathRooted(relative) && relative.Split(Path.DirectorySeparatorChar)[0] != "..";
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
}
