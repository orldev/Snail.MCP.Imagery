using Snail.Sdk.Mcp.Hosting.Answers;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Application;

/// <summary>Work whose request is in order: it can begin.</summary>
/// <typeparam name="T">What it ends with.</typeparam>
/// <param name="RunAsync">Does the work, telling how far it is.</param>
public sealed record JobWork<T>(Func<IProgress<JobProgress>, CancellationToken, Task<Answer<T>>> RunAsync)
{
    /// <summary>A small copy of each picture the work made, there once it has ended; none for work that makes no pictures.</summary>
    public IReadOnlyList<ReadOnlyMemory<byte>> Previews { get; init; } = [];
}
