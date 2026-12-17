using System.Runtime.InteropServices;

namespace Snail.Imagery.Server.Adapters.Programs;

/// <summary>A program run in a process group of its own, so that what it leaves behind is stopped with it.</summary>
/// <remarks>
/// A child that outlives mflux or hf is handed to launchd and is in no tree of the server's any more, with the memory of a
/// model still in its hands; the group it was born in is what still finds it. .NET starts no program in a group of its
/// own, so this program makes the group for itself and then becomes the other one.
/// </remarks>
internal static partial class ProcessGroup
{
    /// <summary>The command of this program that becomes another one in a group of its own.</summary>
    public const string Command = "group";

    private const int KillSignal = 9;

    private const int CannotStart = 127;

    /// <summary>Becomes <paramref name="program"/>, the program and its arguments, in a process group of its own; answers only when it cannot.</summary>
    /// <remarks>Without a group of its own the program still runs, as every program did before; only what it leaves behind then lives on.</remarks>
    public static int Run(IReadOnlyList<string> program)
    {
        _ = SetGroup(0, 0);

        nint[] words = [.. program.Select(Marshal.StringToCoTaskMemUTF8), 0];
        _ = Become(program[0], words);
        Console.Error.WriteLine($"{program[0]} cannot be started: {Marshal.GetLastPInvokeErrorMessage()}");

        return CannotStart;
    }

    /// <summary>Stops every process still in the group the program of <paramref name="leader"/> began.</summary>
    /// <remarks>A group lives as long as one of its processes, and an id is not given again while it does: a group that is gone is answered with an error and nothing else.</remarks>
    public static void Stop(int leader)
    {
        if (leader > 1)
            _ = Kill(-leader, KillSignal);
    }

    [LibraryImport("libc", EntryPoint = "setpgid", SetLastError = true)]
    private static partial int SetGroup(int process, int group);

    [LibraryImport("libc", EntryPoint = "execvp", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
    private static partial int Become(string program, nint[] words);

    [LibraryImport("libc", EntryPoint = "kill", SetLastError = true)]
    private static partial int Kill(int process, int signal);
}
