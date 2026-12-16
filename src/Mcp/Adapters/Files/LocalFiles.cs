using System.Text.Json;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Adapters.Files;

/// <summary>The disk of this machine.</summary>
public sealed class LocalFiles : ILocalFiles
{
    private const string WritableFolder = "Name a file in a folder this machine can write to.";

    /// <inheritdoc/>
    public AnswerFailure? ProblemOfPicture(string name, string picture)
    {
        if (!Path.IsPathFullyQualified(picture) || !File.Exists(picture))
            return Refusals.Arguments($"{name} is '{picture}'; it is the absolute path of a file on this machine.", "Send the path of a PNG, JPEG or WebP file that is there.");

        long bytes = new FileInfo(picture).Length;

        return bytes > ImageryLimits.MostPictureBytes
            ? Refusals.Arguments($"The picture '{picture}' takes {bytes} bytes; the most is {ImageryLimits.MostPictureBytes}.", "Save it smaller or as a JPEG and send that.")
            : null;
    }

    /// <inheritdoc/>
    public AnswerFailure? ProblemOfPlace(string file, string extension)
    {
        bool isNamed = string.Equals(Path.GetExtension(file), extension, StringComparison.OrdinalIgnoreCase);

        if (!Path.IsPathFullyQualified(file) || !isNamed)
            return Refusals.Arguments($"file is '{file}'; it is the absolute path of a {extension} file.", $"Send a path such as /Users/me/pictures/lemon{extension}.");

        try
        {
            string folder = Directory.CreateDirectory(Path.GetDirectoryName(file)!).FullName;
            string trial = Path.Combine(folder, $".{Guid.NewGuid():N}");
            using FileStream tried = new(trial, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);

            return null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Refusals.Arguments($"Nothing can be saved as '{file}': {failure.Message}", WritableFolder);
        }
    }

    /// <inheritdoc/>
    public Answer<IReadOnlyList<string>> Find(IReadOnlyList<string> paths, string? excluded, CancellationToken cancellationToken) =>
        PictureSet.Of(paths, excluded, cancellationToken);

    /// <inheritdoc/>
    public PictureStamp? StampOf(string file)
    {
        FileInfo found = new(file);

        return found.Exists ? new PictureStamp(found.Length, found.LastWriteTimeUtc) : null;
    }

    /// <inheritdoc/>
    public async Task<Answer<ReadOnlyMemory<byte>>> ReadAsync(string picture, CancellationToken cancellationToken)
    {
        try
        {
            return Answer.Ok<ReadOnlyMemory<byte>>(await File.ReadAllBytesAsync(picture, cancellationToken));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Refusals.Arguments(failure.Message, "Name a picture this machine can read.");
        }
    }

    /// <inheritdoc/>
    public async Task<Answer<string>> SaveAsync(string file, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        try
        {
            return Answer.Ok(await NewFile.WriteAsync(file, bytes, cancellationToken));
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Refusals.Unsaved(failure.Message, WritableFolder);
        }
    }

    /// <inheritdoc/>
    public Task<Answer<string>> SaveAsync(string file, VectorFile vectors, CancellationToken cancellationToken) =>
        SaveAsync(file, JsonSerializer.SerializeToUtf8Bytes(vectors, VectorFileJson.Default.VectorFile), cancellationToken);
}
