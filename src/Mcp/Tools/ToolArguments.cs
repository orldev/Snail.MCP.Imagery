using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;

namespace Snail.MCP.Imagery.Tools;

/// <summary>What is wrong with the arguments of a call, found before anything is asked of the Imagery server.</summary>
internal static class ToolArguments
{
    /// <summary>A refusal of the call as it is written.</summary>
    public static AnswerFailure Failed(string error, string hint) => Answer.Failed(error, hint, "arguments");

    /// <summary>Why a job cannot be waited for that long; null when it can.</summary>
    public static AnswerFailure? ProblemOfWait(int wait) =>
        wait < 0 ? Failed($"wait is {wait}; it is 0 seconds or more.", "Send 0 to answer at once, or the seconds to wait.") : null;

    /// <summary>Why a picture cannot be saved under that name; null when it can.</summary>
    public static AnswerFailure? ProblemOfFile(string file)
    {
        bool isPicture = string.Equals(Path.GetExtension(file), PictureFile.Extension, StringComparison.OrdinalIgnoreCase);

        return Path.IsPathFullyQualified(file) && isPicture
            ? null
            : Failed($"file is '{file}'; it is the absolute path of a {PictureFile.Extension} file.", "Send a path such as /Users/me/pictures/lemon.png.");
    }

    /// <summary>Makes the folder of <paramref name="file"/>; why it cannot be made, or null when it is there.</summary>
    /// <remarks>Made before the work is asked for and not after minutes of it.</remarks>
    public static AnswerFailure? ProblemOfFolder(string file)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);

            return null;
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            return Failed($"The folder of '{file}' cannot be made: {failure.Message}", "Name a file in a folder this machine can write to.");
        }
    }
}
