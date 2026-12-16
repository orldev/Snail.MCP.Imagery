using Snail.MCP.Imagery.Pictures;
using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Toolkit.Imagery;

namespace Snail.MCP.Imagery.Tools;

/// <summary>What is wrong with the arguments of a call, found before anything is asked of the Imagery server.</summary>
internal static class ToolArguments
{
    /// <summary>A refusal of the call as it is written.</summary>
    public static AnswerFailure Failed(string error, string hint) => Answer.Failed(error, hint, "arguments");

    /// <summary>Why a job cannot be waited for that long; null when it can.</summary>
    public static AnswerFailure? ProblemOfWait(int wait) =>
        wait < 0 ? Failed($"wait is {wait}; it is 0 seconds or more.", "Send 0 to answer at once, or the seconds to wait.") : null;

    /// <summary>Why nothing can be saved under that name; null when it can.</summary>
    /// <param name="file">The name.</param>
    /// <param name="extension">What it has to end with.</param>
    public static AnswerFailure? ProblemOfFile(string file, string extension = PictureFile.Extension)
    {
        bool isNamed = string.Equals(Path.GetExtension(file), extension, StringComparison.OrdinalIgnoreCase);

        return Path.IsPathFullyQualified(file) && isNamed
            ? null
            : Failed($"file is '{file}'; it is the absolute path of a {extension} file.", $"Send a path such as /Users/me/pictures/lemon{extension}.");
    }

    /// <summary>Why a picture cannot be sent; null when it can.</summary>
    /// <param name="name">The parameter that names it.</param>
    /// <param name="picture">Its path.</param>
    public static AnswerFailure? ProblemOfPicture(string name, string picture)
    {
        if (!Path.IsPathFullyQualified(picture) || !File.Exists(picture))
            return Failed($"{name} is '{picture}'; it is the absolute path of a file on this machine.", "Send the path of a PNG, JPEG or WebP file that is there.");

        long bytes = new FileInfo(picture).Length;

        return bytes > ImageryLimits.MostPictureBytes
            ? Failed($"The picture '{picture}' takes {bytes} bytes; the most is {ImageryLimits.MostPictureBytes}.", "Save it smaller or as a JPEG and send that.")
            : null;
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
