using System.Globalization;

namespace Snail.MCP.Imagery.Domain;

/// <summary>How the pictures the server makes are named.</summary>
public static class PictureFile
{
    /// <summary>The extension of every picture the server makes.</summary>
    public const string Extension = ".png";

    /// <summary>Whether a name can be that of a file below the folder it is meant for.</summary>
    public static bool IsName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && !Path.IsPathRooted(name) && name.Split('/', '\\').All(part => part.Trim() is not ("" or "." or ".."));

    /// <summary>The name with the extension of a picture: lemon.png for lemon and for lemon.png.</summary>
    public static string NameOf(string name) => name.EndsWith(Extension, StringComparison.OrdinalIgnoreCase) ? name : $"{name}{Extension}";

    /// <summary>Whether a file has the wanted name, or one it got because the name was taken: lemon-2.png for lemon.png.</summary>
    public static bool IsNamedAfter(string file, string wanted)
    {
        string stem = Path.ChangeExtension(wanted, null);
        string rest = Path.ChangeExtension(file, null);

        return rest == stem || (rest.StartsWith($"{stem}-", StringComparison.Ordinal) && int.TryParse(rest.AsSpan(stem.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    /// <summary>The name of the mask that goes with a cutout: lemon-mask.png beside lemon.png.</summary>
    public static string MaskOf(string file) =>
        Path.Combine(Path.GetDirectoryName(file) ?? "", $"{Path.GetFileNameWithoutExtension(file)}-mask{Path.GetExtension(file)}");
}
