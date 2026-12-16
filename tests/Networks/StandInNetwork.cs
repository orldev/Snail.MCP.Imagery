namespace Snail.Imagery.Testing;

/// <summary>The tiny networks of this folder, which take and give what the real ones do.</summary>
internal static class StandInNetwork
{
    /// <summary>Copies the network <paramref name="name"/> to <paramref name="place"/> as a file the server takes for whole weights.</summary>
    /// <remarks>
    /// The server tells a whole model by its size, so the network is padded to it: with a description of nothing but
    /// zeros, field 6 of an ONNX model, which the disk does not keep and the runtime reads over.
    /// </remarks>
    public static void Write(string name, string place, long bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(place)!);
        using FileStream file = File.Create(place);
        file.Write(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Networks", $"{name}.onnx")));
        file.WriteByte((6 << 3) | 2);

        for (long left = bytes; left > 0; left >>= 7)
            file.WriteByte((byte)(left > 0x7F ? (left & 0x7F) | 0x80 : left));

        file.SetLength(file.Position + bytes);
    }

    /// <summary>Copies the file <paramref name="name"/> to <paramref name="place"/> as it is, beside a network that has the size already.</summary>
    public static void Copy(string name, string place)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(place)!);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Networks", name), place);
    }
}
