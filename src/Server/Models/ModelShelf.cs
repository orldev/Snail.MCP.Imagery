using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;

namespace Snail.Imagery.Server.Models;

/// <summary>The weights on this Mac, as the Hugging Face cache holds them.</summary>
/// <remarks>
/// A snapshot is a folder of links, and the files they lead to may be shared between models: the size of a model is the
/// size of what its links reach, not of its own folder.
/// </remarks>
internal sealed class ModelShelf
{
    private const string WholeFolder = "/*";

    private static readonly EnumerationOptions Everywhere = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None };

    private readonly ConcurrentDictionary<string, bool> _withdrawn = new(StringComparer.Ordinal);

    /// <summary>Opens the cache, made when it is not there.</summary>
    public ModelShelf(IOptions<ServerSettings> settings)
    {
        Folder = ServerSettings.Resolved(settings.Value.ModelsFolder);
        Directory.CreateDirectory(Folder);
    }

    /// <summary>The folder of the cache.</summary>
    public string Folder { get; }

    /// <summary>Free space on the disk of the weights.</summary>
    public long FreeBytes => new DriveInfo(Folder).AvailableFreeSpace;

    /// <summary>Whether all the weights of <paramref name="model"/> are there to run it.</summary>
    public bool IsInstalled(KnownModel model) => !IsWithdrawn(model) && BytesOf(model) >= model.Bytes;

    /// <summary>Whether <paramref name="model"/> is being removed at this moment.</summary>
    public bool IsWithdrawn(KnownModel model) => _withdrawn.ContainsKey(model.Name);

    /// <summary>Whether the cache holds anything of <paramref name="model"/>, whole or not.</summary>
    public bool HasFilesOf(KnownModel model) => model.Parts.Any(HasFilesOf);

    /// <summary>Whether the cache holds anything of the repository of <paramref name="part"/>.</summary>
    public bool HasFilesOf(WeightPart part) => Directory.Exists(FolderOf(part));

    /// <summary>How much of <paramref name="model"/> is there in whole files.</summary>
    public long BytesOf(KnownModel model)
    {
        IEnumerable<FileInfo> files = model.Parts.SelectMany(FilesIn).Select(Target);

        return files.DistinctBy(file => file.FullName).Where(file => file.Exists).Sum(file => file.Length);
    }

    /// <summary>The paths of <see cref="KnownModel.Files"/>, for a model that names files alone.</summary>
    public IReadOnlyList<string> FilesOf(KnownModel model) => PathsOf(model.Parts[0]);

    /// <summary>The path of the file of <see cref="KnownModel.Adapter"/>; null for a model without one.</summary>
    public string? AdapterOf(KnownModel model) => model.Adapter is { } adapter ? PathsOf(adapter)[0] : null;

    /// <summary>How much of <paramref name="model"/> is there in files whose download goes on.</summary>
    public long IncompleteBytesOf(KnownModel model) => IncompleteOf(model).Where(file => file.Exists).Sum(file => file.Length);

    /// <summary>Deletes what a stopped download of <paramref name="model"/> left unfinished.</summary>
    /// <remarks>The next download gives its files new names and never goes on with these.</remarks>
    public void DeleteIncomplete(KnownModel model)
    {
        foreach (FileInfo file in IncompleteOf(model))
            file.Delete();
    }

    /// <summary>Deletes the folders of <paramref name="model"/> no file of which ever arrived whole.</summary>
    /// <remarks>A download stopped in its first seconds leaves a folder without a snapshot, and hf does not see a model in that.</remarks>
    public void DeleteBegun(KnownModel model)
    {
        foreach (DirectoryInfo folder in model.Parts.Select(part => new DirectoryInfo(FolderOf(part))))
        {
            if (folder.Exists && !Directory.Exists(Path.Combine(folder.FullName, "snapshots")))
                folder.Delete(recursive: true);
        }
    }

    /// <summary>Takes a model off the shelf while its files are deleted: nothing begins to work with it.</summary>
    public void Withdraw(KnownModel model) => _withdrawn.TryAdd(model.Name, true);

    /// <summary>Puts it back, with the files it has by now.</summary>
    public void Return(KnownModel model) => _withdrawn.TryRemove(model.Name, out _);

    private List<FileInfo> IncompleteOf(KnownModel model)
    {
        IEnumerable<DirectoryInfo> blobs = model.Parts.Select(part => new DirectoryInfo(Path.Combine(FolderOf(part), "blobs")));

        return [.. blobs.Where(folder => folder.Exists).SelectMany(folder => folder.EnumerateFiles("*.incomplete"))];
    }

    private IEnumerable<FileInfo> FilesIn(WeightPart part) => part.Files.SelectMany(file => FilesOf(part, file));

    private IEnumerable<FileInfo> FilesOf(WeightPart part, string file)
    {
        bool isFolder = file.EndsWith(WholeFolder, StringComparison.Ordinal);
        string path = Path.Combine(SnapshotOf(part), isFolder ? file[..^WholeFolder.Length] : file);

        if (isFolder)
            return Directory.Exists(path) ? new DirectoryInfo(path).EnumerateFiles("*", Everywhere) : [];

        return Path.Exists(path) ? [new FileInfo(path)] : [];
    }

    private IReadOnlyList<string> PathsOf(WeightPart part) => [.. part.Files.Select(file => Path.Combine(SnapshotOf(part), file))];

    private string SnapshotOf(WeightPart part) => Path.Combine(FolderOf(part), "snapshots", part.Revision);

    private string FolderOf(WeightPart part) =>
        Path.Combine(Folder, $"models--{part.Repository.Replace("/", "--", StringComparison.Ordinal)}");

    private static FileInfo Target(FileInfo file) => file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
}
