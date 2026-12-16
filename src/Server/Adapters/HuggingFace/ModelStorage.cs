using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;

namespace Snail.Imagery.Server.Adapters.HuggingFace;

/// <summary>The weights on this Mac, as the Hugging Face cache holds them.</summary>
/// <remarks>
/// A snapshot is a folder of links, and the files they lead to may be shared between models: the size of a model is the
/// size of what its links reach, not of its own folder.
/// </remarks>
internal sealed class ModelStorage : IModelStorage
{
    private const string WholeFolder = "/*";

    private static readonly EnumerationOptions Everywhere = new() { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.None };

    private readonly ConcurrentDictionary<string, bool> _withdrawn = new(StringComparer.Ordinal);

    /// <summary>Opens the cache, made when it is not there.</summary>
    public ModelStorage(IOptions<ServerSettings> settings)
    {
        Folder = ServerSettings.Resolved(settings.Value.ModelsFolder);
        Directory.CreateDirectory(Folder);
    }

    /// <summary>The folder of the cache.</summary>
    public string Folder { get; }

    /// <inheritdoc/>
    public long FreeBytes => new DriveInfo(Folder).AvailableFreeSpace;

    /// <inheritdoc/>
    public bool IsInstalled(KnownModel model) => !IsWithdrawn(model) && BytesOf(model) >= model.Bytes;

    /// <inheritdoc/>
    public bool IsWithdrawn(KnownModel model) => _withdrawn.ContainsKey(model.Name);

    /// <inheritdoc/>
    public bool HasFilesOf(KnownModel model) => model.Parts.Any(HasFilesOf);

    /// <summary>Whether the cache holds anything of the repository of <paramref name="part"/>.</summary>
    public bool HasFilesOf(RepositoryFiles part) => Directory.Exists(FolderOf(part));

    /// <inheritdoc/>
    public long BytesOf(KnownModel model)
    {
        IEnumerable<FileInfo> files = model.Parts.SelectMany(FilesIn).Select(Target);

        return files.DistinctBy(file => file.FullName).Where(file => file.Exists).Sum(file => file.Length);
    }

    /// <inheritdoc/>
    public IReadOnlyList<string> FilesOf(KnownModel model) => PathsOf(model.Parts[0]);

    /// <summary>The path of the file of <see cref="KnownModel.Adapter"/>; null for a model without one.</summary>
    public string? AdapterOf(KnownModel model) => model.Adapter is { } adapter ? PathsOf(adapter)[0] : null;

    /// <inheritdoc/>
    public long IncompleteBytesOf(KnownModel model) => IncompleteOf(model).Where(file => file.Exists).Sum(file => file.Length);

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public void Withdraw(KnownModel model) => _withdrawn.TryAdd(model.Name, true);

    /// <inheritdoc/>
    public void Return(KnownModel model) => _withdrawn.TryRemove(model.Name, out _);

    private List<FileInfo> IncompleteOf(KnownModel model)
    {
        IEnumerable<DirectoryInfo> blobs = model.Parts.Select(part => new DirectoryInfo(Path.Combine(FolderOf(part), "blobs")));

        return [.. blobs.Where(folder => folder.Exists).SelectMany(folder => folder.EnumerateFiles("*.incomplete"))];
    }

    private IEnumerable<FileInfo> FilesIn(RepositoryFiles part) => part.Files.SelectMany(file => FilesOf(part, file));

    private IEnumerable<FileInfo> FilesOf(RepositoryFiles part, string file)
    {
        bool isFolder = file.EndsWith(WholeFolder, StringComparison.Ordinal);
        string path = Path.Combine(SnapshotOf(part), isFolder ? file[..^WholeFolder.Length] : file);

        if (isFolder)
            return Directory.Exists(path) ? new DirectoryInfo(path).EnumerateFiles("*", Everywhere) : [];

        return Path.Exists(path) ? [new FileInfo(path)] : [];
    }

    private IReadOnlyList<string> PathsOf(RepositoryFiles part) => [.. part.Files.Select(file => Path.Combine(SnapshotOf(part), file))];

    private string SnapshotOf(RepositoryFiles part) => Path.Combine(FolderOf(part), "snapshots", part.Revision);

    private string FolderOf(RepositoryFiles part) =>
        Path.Combine(Folder, $"models--{part.Repository.Replace("/", "--", StringComparison.Ordinal)}");

    private static FileInfo Target(FileInfo file) => file.ResolveLinkTarget(returnFinalTarget: true) as FileInfo ?? file;
}
