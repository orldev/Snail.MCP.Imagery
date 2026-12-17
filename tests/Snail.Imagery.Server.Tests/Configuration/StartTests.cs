using System.Diagnostics;
using Snail.Imagery.Server.Configuration;
using Snail.Sdk.Mcp.Testing;

namespace Snail.Imagery.Server.Tests.Configuration;

/// <summary>
/// A settings file the server cannot use stops it with one line and exit code 1: launchd starts it again every 30
/// seconds, and a trace each time buried the line that said what to fix.
/// </summary>
/// <remarks>The program beside the tests, or the native one <see cref="Variable"/> names: a native build binds settings with generated code.</remarks>
public sealed class StartTests : IDisposable
{
    private const string Variable = "SNAIL_IMAGERY_HTTP_SERVER";

    private static readonly TimeSpan Enough = TimeSpan.FromSeconds(60);

    private readonly string _root = TestFolder.Create();

    [Theory]
    [InlineData(null, "there is no such file")]
    [InlineData("""{ "Imagery": { "Clients": [ """, "cannot be read as JSON")]
    [InlineData("""{ "Imagery": { "KeptFor": "a while", "Clients": [ { "Name": "folio", "KeyHash": "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" } ] } }""", "KeptFor")]
    public async Task Start_WithAnUnusableSettingsFile_SaysWhyInOneLine(string? content, string reason)
    {
        string file = Path.Combine(_root, "settings.json");

        if (content is not null)
            await File.WriteAllTextAsync(file, content);

        (int exitCode, string said) = await RunAsync(file);

        Assert.Equal(1, exitCode);
        Assert.Contains(reason, Assert.Single(said.Split('\n', StringSplitOptions.RemoveEmptyEntries)), StringComparison.Ordinal);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private async Task<(int ExitCode, string Said)> RunAsync(string file)
    {
        string? native = Environment.GetEnvironmentVariable(Variable);
        ProcessStartInfo start = new(string.IsNullOrEmpty(native) ? "dotnet" : native) { WorkingDirectory = _root, RedirectStandardError = true };

        if (string.IsNullOrEmpty(native))
            start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "snail-imagery-server.dll"));

        start.Environment[SettingsFile.Variable] = file;
        start.Environment["Urls"] = $"http://127.0.0.1:{Ports.Free()}";
        start.Environment["Imagery__DataFolder"] = Path.Combine(_root, "data");

        using Process process = Process.Start(start)!;
        using CancellationTokenSource limit = new(Enough);
        Task<string> said = process.StandardError.ReadToEndAsync(limit.Token);

        try
        {
            await process.WaitForExitAsync(limit.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);

            throw;
        }

        return (process.ExitCode, await said);
    }
}
