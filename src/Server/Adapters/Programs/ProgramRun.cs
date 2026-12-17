using System.Diagnostics;

namespace Snail.Imagery.Server.Adapters.Programs;

/// <summary>One run of a program from its start to its end.</summary>
internal static class ProgramRun
{
    private const int KeptLines = 12;

    /// <summary>How long the last lines of a program that has ended are waited for.</summary>
    private static readonly TimeSpan LastWords = TimeSpan.FromSeconds(2);

    private const string Assembly = "snail-imagery-server.dll";

    /// <summary>A start of another program, in a process group of its own, with both streams read here.</summary>
    public static ProcessStartInfo StartOf(string program, IEnumerable<string> arguments)
    {
        (string itself, IReadOnlyList<string> before) = Itself();

        return Read(new ProcessStartInfo(itself, [.. before, ProcessGroup.Command, program, .. arguments]));
    }

    /// <summary>A start of this very program, told what to do, with both streams read here.</summary>
    /// <remarks>It starts nothing of its own, so it needs no group.</remarks>
    public static ProcessStartInfo StartOfItself(IEnumerable<string> arguments)
    {
        (string itself, IReadOnlyList<string> before) = Itself();

        return Read(new ProcessStartInfo(itself, [.. before, .. arguments]));
    }

    /// <summary>Runs a program to its end; cancelling stops it and everything it started.</summary>
    /// <remarks>
    /// The end is the program's own and not that of its output: <see cref="Process.WaitForExitAsync"/> waits for both, and a
    /// child left behind with the output in its hands held the queue for as long as it lived, past every limit.
    /// </remarks>
    public static async Task<ProgramEnd> RunAsync(ProcessStartInfo start, CancellationToken cancellationToken)
    {
        using Process process = new() { StartInfo = start };
        LastLines said = new(KeptLines);
        LastLines complained = new(KeptLines);
        TaskCompletionSource ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        process.OutputDataReceived += (_, line) => said.Add(line.Data);
        process.ErrorDataReceived += (_, line) => complained.Add(line.Data);
        process.Exited += (_, _) => ended.TrySetResult();
        process.EnableRaisingEvents = true;

        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await ended.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            ProcessGroup.Stop(process.Id);
            await ended.Task;

            throw;
        }

        ProcessGroup.Stop(process.Id);
        await HearOutAsync(process);

        return new ProgramEnd(process.ExitCode, (complained.IsEmpty ? said : complained).ToString());
    }

    /// <remarks>The published program is one file. Built and not published it is an assembly beside whatever hosts it, which dotnet runs.</remarks>
    private static (string Program, IReadOnlyList<string> Arguments) Itself()
    {
        string assembly = Path.Combine(AppContext.BaseDirectory, Assembly);

        return File.Exists(assembly) ? ("dotnet", [assembly]) : (Environment.ProcessPath!, []);
    }

    private static ProcessStartInfo Read(ProcessStartInfo start)
    {
        start.RedirectStandardOutput = true;
        start.RedirectStandardError = true;
        start.UseShellExecute = false;

        return start;
    }

    private static async Task HearOutAsync(Process process)
    {
        try
        {
            await process.WaitForExitAsync(CancellationToken.None).WaitAsync(LastWords);
        }
        catch (TimeoutException)
        {
            return;
        }
    }
}
