using BenchmarkDotNet.Running;
using Snail.MCP.Imagery.Benchmarks;

BenchmarkSwitcher.FromAssembly(typeof(DiagnosticsBenchmarks).Assembly).Run(args);
