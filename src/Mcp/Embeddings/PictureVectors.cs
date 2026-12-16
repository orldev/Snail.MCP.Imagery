using Snail.Sdk.Mcp.Hosting.Jobs;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Embeddings;

namespace Snail.MCP.Imagery.Embeddings;

/// <summary>The vectors of pictures of this machine: the remembered ones, and the server's for those that are new or have changed.</summary>
/// <param name="memory">The vectors made before.</param>
public sealed class PictureVectors(VectorMemory memory)
{
    /// <summary>The vectors of <paramref name="files"/>; a picture that cannot be read does not stop the others.</summary>
    /// <remarks>What was made is remembered even when the work is stopped or fails half way, so the next call goes on from there.</remarks>
    /// <param name="embeddings">The Imagery server.</param>
    /// <param name="files">The pictures.</param>
    /// <param name="maker">What makes the vectors.</param>
    /// <param name="progress">Told before each batch.</param>
    /// <param name="cancellationToken">Stops the work.</param>
    public async Task<EmbeddedPictures> OfAsync(
        IEmbeddings embeddings,
        IReadOnlyList<string> files,
        VectorMaker maker,
        IProgress<JobProgress> progress,
        CancellationToken cancellationToken)
    {
        IReadOnlyDictionary<string, ReadOnlyMemory<float>> remembered = memory.Recall(files, maker);
        IReadOnlyList<string> unknown = [.. files.Where(file => !remembered.ContainsKey(file))];
        List<StampedVector> made = [];
        List<UnreadPicture> unread = [];
        int sent = 0;

        try
        {
            int done = 0;

            foreach (IReadOnlyList<string> batch in BatchesOf(unknown))
            {
                progress.Report(new JobProgress(done, unknown.Count, $"{done} of {unknown.Count} new pictures looked at"));
                IReadOnlyList<SentPicture> read = await ReadAsync(batch, unread, cancellationToken);
                await EmbedAsync(embeddings, read, maker, made, unread, cancellationToken);
                sent += read.Count;
                done += batch.Count;
            }
        }
        finally
        {
            if (made.Count > 0)
                memory.Remember(made, maker);
        }

        Dictionary<string, ReadOnlyMemory<float>> vectors = new(remembered, StringComparer.Ordinal);

        foreach (StampedVector picture in made)
            vectors[picture.File] = picture.Vector;

        IReadOnlyList<KeptPicture> known = [.. files.Where(vectors.ContainsKey).Select(file => new KeptPicture(file, vectors[file]))];

        return new EmbeddedPictures(known, unread, sent);
    }

    private static async Task EmbedAsync(
        IEmbeddings embeddings,
        IReadOnlyList<SentPicture> read,
        VectorMaker maker,
        List<StampedVector> made,
        List<UnreadPicture> unread,
        CancellationToken cancellationToken)
    {
        if (read.Count == 0)
            return;

        EmbeddingRequest request = new() { Model = maker.Model };
        EmbeddingReport report = await embeddings.EmbedAsync([.. read.Select(picture => picture.Bytes)], request, cancellationToken);

        foreach (Embedding embedding in report.Embeddings)
        {
            SentPicture picture = read[embedding.Number - 1];

            if (embedding.Failure is { } failure)
                unread.Add(new UnreadPicture(picture.File, failure.Error));
            else
                made.Add(new StampedVector(picture.File, picture.Stamp, embedding.Vector));
        }
    }

    private static IEnumerable<IReadOnlyList<string>> BatchesOf(IReadOnlyList<string> files)
    {
        List<string> batch = [];
        long bytes = 0;

        foreach (string file in files)
        {
            long size = PictureStamp.Of(file)?.Bytes ?? 0;

            if (batch.Count > 0 && (batch.Count == EmbeddingLimits.MostPictures || bytes + size > EmbeddingLimits.MostBytes))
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

    private static async Task<IReadOnlyList<SentPicture>> ReadAsync(IReadOnlyList<string> files, List<UnreadPicture> unread, CancellationToken cancellationToken)
    {
        List<SentPicture> read = [];

        foreach (string file in files)
        {
            PictureStamp stamp = PictureStamp.Of(file) ?? default;

            if (stamp.Bytes > ImageryLimits.MostPictureBytes)
            {
                unread.Add(new UnreadPicture(file, $"It takes {stamp.Bytes} bytes; the most is {ImageryLimits.MostPictureBytes}."));

                continue;
            }

            try
            {
                read.Add(new SentPicture(file, stamp, await File.ReadAllBytesAsync(file, cancellationToken)));
            }
            catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
            {
                unread.Add(new UnreadPicture(file, failure.Message));
            }
        }

        return read;
    }

    /// <summary>A picture on its way to the server.</summary>
    /// <param name="File">Its absolute path.</param>
    /// <param name="Stamp">What it was before it was read.</param>
    /// <param name="Bytes">The file.</param>
    private sealed record SentPicture(string File, PictureStamp Stamp, ReadOnlyMemory<byte> Bytes);
}
