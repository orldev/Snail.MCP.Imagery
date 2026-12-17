namespace Snail.MCP.Imagery.Adapters.Files;

/// <summary>What this server keeps for itself on this machine, in folders for their owner alone: it names the pictures and the words of a person.</summary>
internal static class PrivateFile
{
    /// <summary>Writes a file whole or not at all, over the one that is there; its folder is made when there is none.</summary>
    public static void Write(string file, ReadOnlySpan<byte> bytes)
    {
        string draft = $"{file}.{Guid.NewGuid():N}";

        MakeFolder(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(draft, bytes);
        File.Move(draft, file, overwrite: true);
    }

    private static void MakeFolder(string folder)
    {
        if (OperatingSystem.IsWindows())
            Directory.CreateDirectory(folder);
        else
            Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
