using System.Globalization;
using Microsoft.Extensions.Options;
using SkiaSharp;
using Snail.Imagery.Server.Configuration;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Pictures;

/// <summary>The pictures on the disk: a folder per piece of work with what came of it, and the pictures a piece of work begins with.</summary>
internal sealed class PictureFolders
{
    /// <summary>How long a picture may take to arrive before what is there of it counts as left behind.</summary>
    private static readonly TimeSpan LongestArrival = TimeSpan.FromHours(1);

    private readonly string _root;

    private readonly string _sources;

    private readonly string _arrivals;

    /// <summary>Opens the folders, made when they are not there.</summary>
    public PictureFolders(IOptions<ServerSettings> settings)
    {
        string data = ServerSettings.Resolved(settings.Value.DataFolder);

        _root = Directory.CreateDirectory(Path.Combine(data, "pictures")).FullName;
        _sources = Directory.CreateDirectory(Path.Combine(data, "sources")).FullName;
        _arrivals = Directory.CreateDirectory(Path.Combine(data, "arrivals")).FullName;
    }

    /// <summary>Free space on the disk of the pictures.</summary>
    public long FreeBytes => new DriveInfo(_root).AvailableFreeSpace;

    /// <summary>An empty folder for a piece of work, whatever an earlier attempt left in it.</summary>
    public string Fresh(Guid id)
    {
        Remove(id);

        return Directory.CreateDirectory(FolderOf(id)).FullName;
    }

    /// <summary>Writes what a client sends to a file of its own, whose path is the answer.</summary>
    /// <remarks>It is nobody's until <see cref="KeepSources"/>: the caller deletes it when nothing comes of it.</remarks>
    public async Task<string> TakeInAsync(IFormFile sent, CancellationToken cancellationToken)
    {
        string file = Path.Combine(_arrivals, Guid.CreateVersion7().ToString("D"));
        await using FileStream stream = File.Create(file);
        await sent.CopyToAsync(stream, cancellationToken);

        return file;
    }

    /// <summary>Takes arrived files in as the pictures a piece of work begins with, in their order.</summary>
    public void KeepSources(Guid id, IReadOnlyList<string> arrived)
    {
        RemoveSources(id);

        foreach ((int index, string file) in arrived.Index())
            File.Move(file, SourceOf(id, index + 1));
    }

    /// <summary>The pictures a piece of work begins with, in their order; empty when the first is not there.</summary>
    public IReadOnlyList<string> FindSources(Guid id) => [.. SourcesOf(id).TakeWhile(File.Exists)];

    /// <summary>Deletes the pictures a piece of work began with, when there are any.</summary>
    public void RemoveSources(Guid id)
    {
        foreach (string source in SourcesOf(id))
            File.Delete(source);
    }

    /// <summary>The file of that number and kind; null when it is not there.</summary>
    public string? Find(Guid id, int number, PictureKind kind)
    {
        string file = FileOf(id, number, kind);

        return File.Exists(file) ? file : null;
    }

    /// <summary>The answer of an endpoint with a file of that kind; null when there is no file.</summary>
    public static IResult? ResultOf(string? file, PictureKind kind) => file is null ? null : TypedResults.PhysicalFile(file, kind.MediaType);

    /// <summary>Takes a file an engine wrote in as a picture of the work, with its preview; null when it is not a picture.</summary>
    public DrawnPicture? Keep(Guid id, int number, int seed, string drawn)
    {
        using SKBitmap? bitmap = File.Exists(drawn) ? SKBitmap.Decode(drawn) : null;

        if (bitmap is null)
            return null;

        string file = FileOf(id, number, PictureKind.Original);
        Preview.Write(bitmap, FileOf(id, number, PictureKind.Preview));
        File.Move(drawn, file, overwrite: true);

        return new DrawnPicture(number, seed, bitmap.Width, bitmap.Height, new FileInfo(file).Length);
    }

    /// <summary>Deletes what came of a piece of work, when there is any.</summary>
    public void Remove(Guid id)
    {
        string folder = FolderOf(id);

        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    /// <summary>Deletes the files whose work <paramref name="isKnown"/> does not know, and what is left of pictures that never arrived whole.</summary>
    public void RemoveStrays(Func<Guid, bool> isKnown)
    {
        foreach (string folder in Directory.EnumerateDirectories(_root))
        {
            if (Guid.TryParseExact(Path.GetFileName(folder), "D", out Guid id) && !isKnown(id))
                Remove(id);
        }

        foreach (string source in Directory.EnumerateFiles(_sources))
        {
            if (Guid.TryParseExact(Path.GetFileNameWithoutExtension(source), "D", out Guid id) && !isKnown(id))
                RemoveSources(id);
        }

        foreach (FileInfo arrival in new DirectoryInfo(_arrivals).EnumerateFiles().Where(file => DateTime.UtcNow - file.LastWriteTimeUtc > LongestArrival))
            arrival.Delete();
    }

    private string FolderOf(Guid id) => Path.Combine(_root, id.ToString("D"));

    private string FileOf(Guid id, int number, PictureKind kind) => Path.Combine(FolderOf(id), kind.NameOf(number));

    private IEnumerable<string> SourcesOf(Guid id) => Enumerable.Range(1, DrawingLimits.MostPhotos).Select(number => SourceOf(id, number));

    /// <remarks>The first has no number: that is the name an earlier server gave the only one, and its cutouts may still wait.</remarks>
    private string SourceOf(Guid id, int number) =>
        Path.Combine(_sources, number == 1 ? $"{id:D}" : string.Create(CultureInfo.InvariantCulture, $"{id:D}.{number}"));
}
