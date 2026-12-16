namespace Snail.MCP.Imagery.Adapters.Files;

/// <summary>Writes files beside what is already there.</summary>
public static class NewFile
{
    /// <summary>Writes the bytes to <paramref name="file"/>, or to the first free name after it: lemon.png, lemon-2.png, lemon-3.png.</summary>
    /// <remarks>
    /// A file is never written over: the one that is there may be the one somebody chose. A file that could not be written to
    /// its end is taken away: it has the name of the picture and does not open.
    /// </remarks>
    /// <returns>The file that was written.</returns>
    public static async Task<string> WriteAsync(string file, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        FileStream stream = FreeFrom(file);
        bool isWhole = false;

        try
        {
            await using (stream)
                await stream.WriteAsync(bytes, cancellationToken);

            isWhole = true;
        }
        finally
        {
            if (!isWhole)
                File.Delete(stream.Name);
        }

        return stream.Name;
    }

    private static FileStream FreeFrom(string file)
    {
        string stem = Path.Combine(Path.GetDirectoryName(file) ?? "", Path.GetFileNameWithoutExtension(file));
        string extension = Path.GetExtension(file);

        for (int number = 1; ; number++)
        {
            string candidate = number == 1 ? file : $"{stem}-{number}{extension}";

            try
            {
                return new FileStream(candidate, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            }
            catch (IOException) when (Path.Exists(candidate))
            {
                continue;
            }
        }
    }
}
