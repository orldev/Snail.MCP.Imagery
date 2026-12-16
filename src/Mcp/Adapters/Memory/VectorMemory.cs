using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Adapters.Memory;

/// <summary>The vectors made before, kept on this machine so that a picture travels to the Imagery server once.</summary>
/// <remarks>
/// One file for each folder of pictures and maker, replaced whole: of two servers that write it at once the last one wins,
/// and what the other one made is made again the next time. A memory that cannot be read or written costs that work and
/// never the call.
/// </remarks>
/// <param name="folder">Where the memory lies.</param>
/// <param name="files">The files of this machine.</param>
/// <param name="time">The clock.</param>
/// <param name="logger">Told when the memory cannot be read or written.</param>
public sealed partial class VectorMemory(string folder, ILocalFiles files, TimeProvider time, ILogger<VectorMemory> logger) : IVectorMemory
{
    /// <summary>How long the memory of a folder nobody looks into is kept.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromDays(7);

    private const string Extension = ".json";

    private readonly Lock _gate = new();

    /// <inheritdoc/>
    /// <remarks>Every look clears away what nobody has looked into for <see cref="Kept"/>, whether anything new is made after it or not.</remarks>
    public IReadOnlyDictionary<string, ReadOnlyMemory<float>> Recall(IReadOnlyList<string> pictures, VectorMaker maker)
    {
        Dictionary<string, ReadOnlyMemory<float>> recalled = new(StringComparer.Ordinal);

        foreach (IGrouping<string, string> together in pictures.GroupBy(FolderOf))
        {
            string note = NoteOf(together.Key, maker);

            if (Read(note) is not { } remembered)
                continue;

            foreach (string file in together)
            {
                if (remembered.Pictures.GetValueOrDefault(Path.GetFileName(file)) is { } picture && files.StampOf(file) == picture.Stamp)
                    recalled[file] = MemoryMarshal.Cast<byte, float>(picture.Vector).ToArray();
            }

            Touch(note);
        }

        Forget();

        return recalled;
    }

    /// <inheritdoc/>
    public void Remember(IReadOnlyList<StampedVector> vectors, VectorMaker maker)
    {
        lock (_gate)
        {
            foreach (IGrouping<string, StampedVector> pictures in vectors.GroupBy(vector => FolderOf(vector.File)))
                Add(pictures.Key, [.. pictures], maker);
        }
    }

    private void Add(string place, IReadOnlyList<StampedVector> pictures, VectorMaker maker)
    {
        string note = NoteOf(place, maker);
        Dictionary<string, RememberedPicture> kept = Read(note)?.Pictures ?? [];

        foreach (StampedVector picture in pictures)
            kept[Path.GetFileName(picture.File)] = new RememberedPicture(picture.Stamp, MemoryMarshal.AsBytes(picture.Vector.Span).ToArray());

        IReadOnlyList<string> gone = [.. kept.Keys.Where(name => !File.Exists(Path.Combine(place, name)))];

        foreach (string name in gone)
            kept.Remove(name);

        Write(note, new RememberedFolder(place, maker.Model, maker.Revision, kept));
    }

    private static string FolderOf(string file) => Path.GetDirectoryName(file) ?? "";

    private string NoteOf(string pictures, VectorMaker maker)
    {
        byte[] name = SHA256.HashData(Encoding.UTF8.GetBytes($"{maker.Model}\n{maker.Revision}\n{pictures}"));

        return Path.Combine(folder, Convert.ToHexStringLower(name) + Extension);
    }

    private RememberedFolder? Read(string note)
    {
        try
        {
            return File.Exists(note) ? JsonSerializer.Deserialize(File.ReadAllBytes(note), VectorMemoryJson.Default.RememberedFolder) : null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException or JsonException)
        {
            LogFailure(logger, note, failure);

            return null;
        }
    }

    private void Write(string note, RememberedFolder remembered)
    {
        string draft = $"{note}.{Guid.NewGuid():N}";

        try
        {
            MakeFolder();
            File.WriteAllBytes(draft, JsonSerializer.SerializeToUtf8Bytes(remembered, VectorMemoryJson.Default.RememberedFolder));
            File.Move(draft, note, overwrite: true);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            LogFailure(logger, note, failure);
        }
    }

    /// <remarks>For its owner alone: the memory names the pictures of this person.</remarks>
    private void MakeFolder()
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private void Touch(string note)
    {
        try
        {
            File.SetLastWriteTimeUtc(note, time.GetUtcNow().UtcDateTime);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            LogFailure(logger, note, failure);
        }
    }

    /// <remarks>Drafts a stopped server left behind go the same way: they are never touched.</remarks>
    private void Forget()
    {
        if (!Directory.Exists(folder))
            return;

        DateTime oldest = (time.GetUtcNow() - Kept).UtcDateTime;

        try
        {
            foreach (FileInfo note in new DirectoryInfo(folder).EnumerateFiles().Where(note => note.LastWriteTimeUtc < oldest))
                note.Delete();
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            LogFailure(logger, folder, failure);
        }
    }

    [LoggerMessage(LogLevel.Warning, "The memory of vectors at {Place} cannot be read or written; pictures are sent again.")]
    private static partial void LogFailure(ILogger logger, string place, Exception failure);
}
