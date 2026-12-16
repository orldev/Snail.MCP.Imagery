namespace Snail.MCP.Imagery.Application;

/// <summary>The kinds of job, the second part of their resources' address: job://imagery/generate/&lt;id&gt;.</summary>
public static class JobKinds
{
    /// <summary>Drawing from words.</summary>
    public const string Generate = "generate";

    /// <summary>Drawing from photos.</summary>
    public const string Edit = "edit";

    /// <summary>Cutting things out.</summary>
    public const string Cutout = "cutout";

    /// <summary>Making a picture larger.</summary>
    public const string Enlarge = "enlarge";

    /// <summary>Looking for pictures.</summary>
    public const string Search = "search";

    /// <summary>Making vectors for a file.</summary>
    public const string Embed = "embed";

    /// <summary>Downloading a model.</summary>
    public const string Install = "install";
}
