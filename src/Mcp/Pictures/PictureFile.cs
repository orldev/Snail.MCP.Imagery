namespace Snail.MCP.Imagery.Pictures;

/// <summary>How the pictures the server makes are named.</summary>
public static class PictureFile
{
    /// <summary>The extension of every picture the server makes.</summary>
    public const string Extension = ".png";

    /// <summary>The name of the mask that goes with a cutout: lemon-mask.png beside lemon.png.</summary>
    public static string MaskOf(string file) =>
        Path.Combine(Path.GetDirectoryName(file) ?? "", $"{Path.GetFileNameWithoutExtension(file)}-mask{Path.GetExtension(file)}");
}
