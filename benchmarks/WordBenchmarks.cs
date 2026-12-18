using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Logging.Abstractions;
using Snail.Imagery.Server.Adapters.Onnx;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Domain.History;
using Snail.Sdk.Mcp.Testing;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Benchmarks;

/// <summary>Words on both sides: those a search sends to the network, and those a history is searched by.</summary>
[MemoryDiagnoser]
public class WordBenchmarks
{
    private static readonly string Vocabulary = Path.Combine(AppContext.BaseDirectory, "Networks", "pieces.model");

    private static readonly IReadOnlyList<string> Texts = ["a red dress", "красное платье на вешалке", "a lemon on a windowsill at night", "a blue car 🚗"];

    private static readonly DateTimeOffset First = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly string _root = TestFolder.Create();

    private HistoryStore _history = null!;

    /// <summary>A history as full as it is kept, of works a minute apart.</summary>
    [GlobalSetup]
    public async Task RememberAsync()
    {
        _history = new HistoryStore(Path.Combine(_root, "history"), NullLogger<HistoryStore>.Instance);

        for (int number = 0; number < HistoryStore.MaxKept; number++)
        {
            DateTimeOffset endedAt = First.AddMinutes(number);
            await _history.AddAsync(new HistoryEntry { Id = Guid.CreateVersion7(endedAt), Prompt = $"a lemon number {number} on a table", Model = "m", Steps = 4, EndedAt = endedAt }, CancellationToken.None);
        }
    }

    [GlobalCleanup]
    public void Forget() => Directory.Delete(_root, recursive: true);

    /// <summary>Four texts cut into the pieces of the vocabulary, as a search by words does before it sends them.</summary>
    [Benchmark]
    public IReadOnlyList<long[]> Read() => TextTokens.Of(Vocabulary, Texts);

    /// <summary>The newest twenty works of a full history whose words fit.</summary>
    [Benchmark]
    public IReadOnlyList<PastWork> Search() =>
        _history.Search(new HistorySearch(["lemon", "table"], null, DateTimeOffset.MinValue, DateTimeOffset.MaxValue, 20), CancellationToken.None);
}
