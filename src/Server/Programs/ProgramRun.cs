using System.Diagnostics;

namespace Snail.Imagery.Server.Programs;

/// <summary>How a program ended.</summary>
/// <param name="ExitCode">Its exit code.</param>
/// <param name="LastWords">The end of what it complained of, or of what it said when it did not complain.</param>
internal sealed record ProgramEnd(int ExitCode, string LastWords);

/// <summary>One run of a program from its start to its end.</summary>
internal static class ProgramRun
{
    private const int KeptLines = 12;

    /// <summary>A start with both streams read here.</summary>
    public static ProcessStartInfo StartOf(string program, IEnumerable<string> arguments) => new(program, arguments)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };

    /// <summary>Runs a program to its end; cancelling stops it and everything it started.</summary>
    public static async Task<ProgramEnd> RunAsync(ProcessStartInfo start, CancellationToken cancellationToken)
    {
        using Process process = new() { StartInfo = start };
        LastLines said = new(KeptLines);
        LastLines complained = new(KeptLines);

        process.OutputDataReceived += (_, line) => said.Add(line.Data);
        process.ErrorDataReceived += (_, line) => complained.Add(line.Data);

        try
        {
            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);

            throw;
        }

        return new ProgramEnd(process.ExitCode, (complained.IsEmpty ? said : complained).ToString());
    }
}
