using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Application.Embeddings;

/// <summary>The vectors of pictures of this machine: the remembered ones, and the server's for those that are new or have changed.</summary>
/// <param name="cache">The vectors made before.</param>
/// <param name="pictures">The files of this machine.</param>
public sealed class PictureEmbedder(IVectorCache cache, ILocalFiles pictures)
{
    /// <summary>How many new vectors are made before they are remembered.</summary>
    /// <remarks>The cache of a folder is written whole, so not after every batch; and not at the end alone, for a killed server lost all it had made.</remarks>
    private const int RememberedTogether = 512;

    /// <summary>The vectors of <paramref name="files"/>; a picture that cannot be read does not stop the others.</summary>
    /// <remarks>What was made is remembered as the work goes on, and when it is stopped or fails half way, so the next call goes on from there.</remarks>
    /// <param name="embeddings">The Imagery server.</param>
    /// <param name="files">The absolute paths of the pictures, each once.</param>
    /// <param name="model">What makes the vectors.</param>
    /// <param name="progress">Told before each batch.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<EmbeddedPictures> OfAsync(
        IEmbeddings embeddings,
        IReadOnlyList<string> files,
        EmbeddingModel model,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, ReadOnlyMemory<float>> remembered = cache.Recall(files, model);
        IReadOnlyList<string> unknown = [.. files.Where(file => !remembered.ContainsKey(file))];
        List<VersionedVector> made = [];
        List<UnreadablePicture> unread = [];
        int sent = 0;
        int kept = 0;

        try
        {
            int done = 0;

            foreach (IReadOnlyList<string> batch in BatchesOf(unknown))
            {
                progress.Report(new JobProgress(done, unknown.Count, $"{done} of {unknown.Count} new pictures looked at"));
                IReadOnlyList<SentPicture> read = await ReadAsync(batch, unread, cancellationToken);
                await EmbedAsync(embeddings, read, model, made, unread, cancellationToken);
                sent += read.Count;
                done += batch.Count;

                if (made.Count - kept < RememberedTogether)
                    continue;

                cache.Remember(made[kept..], model);
                kept = made.Count;
            }
        }
        finally
        {
            if (made.Count > kept)
                cache.Remember(made[kept..], model);
        }

        Dictionary<string, ReadOnlyMemory<float>> vectors = new(remembered, StringComparer.Ordinal);

        foreach (VersionedVector picture in made)
            vectors[picture.File] = picture.Vector;

        IReadOnlyList<PictureVector> known = [.. files.Where(vectors.ContainsKey).Select(file => new PictureVector(file, vectors[file]))];

        return new EmbeddedPictures(known, unread, sent);
    }

    private static async Task EmbedAsync(
        IEmbeddings embeddings,
        IReadOnlyList<SentPicture> read,
        EmbeddingModel model,
        List<VersionedVector> made,
        List<UnreadablePicture> unread,
        CancellationToken cancellationToken)
    {
        if (read.Count == 0)
            return;

        EmbeddingRequest request = new() { Model = model.Name };
        EmbeddingReport report = await embeddings.EmbedAsync([.. read.Select(picture => picture.Bytes)], request, cancellationToken);

        foreach (Embedding embedding in report.Embeddings)
        {
            SentPicture picture = read[embedding.Number - 1];

            if (embedding.Failure is { } failure)
                unread.Add(new UnreadablePicture(picture.File, failure.Message));
            else
                made.Add(new VersionedVector(picture.File, picture.Version, embedding.Vector));
        }
    }

    private IEnumerable<IReadOnlyList<string>> BatchesOf(IReadOnlyList<string> files)
    {
        List<string> batch = [];
        long bytes = 0;

        foreach (string file in files)
        {
            long size = pictures.VersionOf(file)?.Bytes ?? 0;

            if (batch.Count > 0 && (batch.Count == EmbeddingLimits.MaxPictures || bytes + size > EmbeddingLimits.MaxBytes))
            {
                yield return batch;

                batch = [];
                bytes = 0;
            }

            batch.Add(file);
            bytes += size;
        }

        if (batch.Count > 0)
            yield return batch;
    }

    private async Task<IReadOnlyList<SentPicture>> ReadAsync(IReadOnlyList<string> files, List<UnreadablePicture> unread, CancellationToken cancellationToken)
    {
        List<SentPicture> read = [];

        foreach (string file in files)
        {
            FileVersion version = pictures.VersionOf(file) ?? default;

            if (version.Bytes > ImageryLimits.MaxPictureBytes)
            {
                unread.Add(new UnreadablePicture(file, $"It takes {version.Bytes} bytes; the most is {ImageryLimits.MaxPictureBytes}."));

                continue;
            }

            Answer<ReadOnlyMemory<byte>> found = await pictures.ReadAsync(file, cancellationToken);

            if (found.TryGet(out ReadOnlyMemory<byte> bytes))
                read.Add(new SentPicture(file, version, bytes));
            else
                unread.Add(new UnreadablePicture(file, found.Error));
        }

        return read;
    }

    /// <summary>A picture on its way to the server.</summary>
    /// <param name="File">Its absolute path.</param>
    /// <param name="Version">What it was before it was read.</param>
    /// <param name="Bytes">What the file held when it was read.</param>
    private sealed record SentPicture(string File, FileVersion Version, ReadOnlyMemory<byte> Bytes);
}
