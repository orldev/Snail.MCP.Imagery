namespace Snail.Imagery.Server.Configuration;

/// <summary>Settings the server cannot start with, said to the operator in one line rather than as a crash with a trace.</summary>
/// <param name="message">What is wrong and where, in words the operator can act on.</param>
internal sealed class StartRefusedException(string message) : Exception(message);
