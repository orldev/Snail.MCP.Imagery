namespace Snail.MCP.Imagery.Tools;

/// <summary>What a job says of its place in the line of the Imagery server.</summary>
internal static class LineWords
{
    /// <summary>The place of a work that has not begun as far as is known here.</summary>
    /// <remarks>A work nothing stands before may have begun already: the server is silent until what it was asked about changes, for up to 50 seconds.</remarks>
    /// <param name="ahead">How many works come before it.</param>
    public static string Of(int ahead) => ahead == 0 ? "first in the line, about to begin" : $"waiting, {ahead} ahead";
}
