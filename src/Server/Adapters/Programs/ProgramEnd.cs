namespace Snail.Imagery.Server.Adapters.Programs;

/// <summary>How a program ended.</summary>
/// <param name="ExitCode">0 when it did what it was asked.</param>
/// <param name="LastWords">The end of what it complained of, or of what it said when it did not complain.</param>
internal sealed record ProgramEnd(int ExitCode, string LastWords);
