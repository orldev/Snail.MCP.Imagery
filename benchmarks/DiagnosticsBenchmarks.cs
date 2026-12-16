using BenchmarkDotNet.Attributes;
using ModelContextProtocol.Protocol;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Tools;

namespace Snail.MCP.Imagery.Benchmarks;

/// <summary>The answer of a tool, measured; the shared perf workflow compares its allocations with the baseline.</summary>
[MemoryDiagnoser]
public class DiagnosticsBenchmarks
{
    private readonly DiagnosticsTools _tools = new(new ServerCheck(new ImagerySettings("", "")));

    /// <summary>One diagnosis with no Imagery server set: the answer without the network.</summary>
    [Benchmark]
    public Task<CallToolResult> Diagnose() => _tools.DiagnoseAsync();
}
