namespace Snail.MCP.Imagery.Embeddings;

/// <summary>What tells a picture from what it was before: a file with the same stamp is taken for the same picture.</summary>
/// <param name="Bytes">Its size.</param>
/// <param name="ChangedAt">When it was last written.</param>
public readonly record struct PictureStamp(long Bytes, DateTime ChangedAt)
{
    /// <summary>The stamp of <paramref name="file"/> as it stands; null when there is no such file.</summary>
    public static PictureStamp? Of(string file)
    {
        FileInfo found = new(file);

        return found.Exists ? new PictureStamp(found.Length, found.LastWriteTimeUtc) : null;
    }
}
