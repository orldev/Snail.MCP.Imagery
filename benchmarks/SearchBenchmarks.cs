using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.Logging.Abstractions;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.Memory;
using Snail.MCP.Imagery.Domain.Embeddings;

namespace Snail.MCP.Imagery.Benchmarks;

/// <summary>A search of a folder whose pictures are all remembered: what is left of it on this machine.</summary>
[MemoryDiagnoser]
public class SearchBenchmarks
{
    private const int Pictures = 1000;

    private const int Dimensions = 768;

    private static readonly VectorMaker Maker = new("siglip2-base-224", "r1");

    private readonly string _root = Directory.CreateTempSubdirectory("search-benchmarks-").FullName;

    private IReadOnlyList<string> _files = [];

    private IReadOnlyList<StampedVector> _vectors = [];

    private VectorMemory _memory = null!;

    /// <summary>Lays out the pictures and remembers their vectors.</summary>
    [GlobalSetup]
    public void Remember()
    {
        LocalFiles files = new();
        Random numbers = new(1);
        _files = [.. Enumerable.Range(0, Pictures).Select(number => Path.Combine(_root, $"{number}.png"))];

        foreach (string file in _files)
            File.WriteAllText(file, "a picture");

        _vectors = [.. _files.Select(file => new StampedVector(file, files.StampOf(file)!.Value, VectorOf(numbers)))];
        _memory = new VectorMemory(Path.Combine(_root, "notes"), files, TimeProvider.System, NullLogger<VectorMemory>.Instance);
        _memory.Remember(_vectors, Maker);
    }

    /// <summary>Takes the folder away.</summary>
    [GlobalCleanup]
    public void Remove() => Directory.Delete(_root, recursive: true);

    /// <summary>Reading the remembered vectors and holding every picture against its stamp.</summary>
    [Benchmark]
    public int Recall() => _memory.Recall(_files, Maker).Count;

    /// <summary>Comparing one vector with all of them.</summary>
    [Benchmark]
    public double Compare() => _vectors.Max(picture => Likeness.Of(picture.Vector.Span, _vectors[0].Vector.Span));

    private static float[] VectorOf(Random numbers) => [.. Enumerable.Range(0, Dimensions).Select(_ => numbers.NextSingle() / 16)];
}
