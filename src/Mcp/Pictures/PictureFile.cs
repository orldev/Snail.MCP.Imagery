namespace Snail.MCP.Imagery.Pictures;

/// <summary>Writes pictures beside what is already there.</summary>
public static class PictureFile
{
    /// <summary>The extension of every picture the server makes.</summary>
    public const string Extension = ".png";

    /// <summary>Writes the bytes to <paramref name="file"/>, or to the first free name after it: lemon.png, lemon-2.png, lemon-3.png.</summary>
    /// <remarks>A picture is never written over: the one that is there may be the one somebody chose.</remarks>
    /// <returns>The file that was written.</returns>
    public static async Task<string> WriteAsync(string file, ReadOnlyMemory<byte> bytes, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(file);

        await using FileStream stream = FreeFrom(file);
        await stream.WriteAsync(bytes, cancellationToken);

        return stream.Name;
    }

    /// <summary>The name of the mask that goes with a cutout: lemon-mask.png beside lemon.png.</summary>
    public static string MaskOf(string file) =>
        Path.Combine(Path.GetDirectoryName(file) ?? "", $"{Path.GetFileNameWithoutExtension(file)}-mask{Path.GetExtension(file)}");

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
