using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.Sdk.Mcp.Hosting.Jobs;

namespace Snail.MCP.Imagery.Tools;

/// <summary>Comparing pictures of this machine with each other and with words, by the vectors the Imagery server makes of them.</summary>
/// <param name="jobs">The jobs of this server.</param>
/// <param name="search">What finds pictures.</param>
/// <param name="embeddings">What saves vectors.</param>
[McpServerToolType]
public sealed class EmbeddingTools(Jobs jobs, SearchJobs search, EmbeddingJobs embeddings)
{
    /// <summary>Finds the pictures words describe, or those like another picture, as a job.</summary>
    [McpServerTool(Name = "imagery_search", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = true)]
    [Description(ToolDescriptions.Search)]
    public async Task<CallToolResult> SearchAsync(
        [Description(ToolDescriptions.SearchedPictures)] IReadOnlyList<string> pictures,
        [Description(ToolDescriptions.Words)] string? words = null,
        [Description(ToolDescriptions.Like)] string? like = null,
        [Description(ToolDescriptions.MostFound)] int most = SearchParameters.DefaultFound,
        [Description(ToolDescriptions.EmbeddingModel)] string? model = null,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Search, search.Of(new SearchParameters(pictures)
        {
            Words = words,
            Like = like,
            Most = most,
            Model = model
        }), ImageryToolJson.Default.SearchResult, wait, cancellationToken);

    /// <summary>Turns pictures and texts into vectors and saves them in one file, as a job.</summary>
    [McpServerTool(Name = "imagery_embed", ReadOnly = false, Destructive = false, Idempotent = false, OpenWorld = true)]
    [Description(ToolDescriptions.Embed)]
    public async Task<CallToolResult> EmbedAsync(
        [Description(ToolDescriptions.VectorFile)] string file,
        [Description(ToolDescriptions.EmbeddedPictures)] IReadOnlyList<string>? pictures = null,
        [Description(ToolDescriptions.Texts)] IReadOnlyList<string>? texts = null,
        [Description(ToolDescriptions.EmbeddingModel)] string? model = null,
        [Description(ToolDescriptions.Wait)] int wait = 60,
        CancellationToken cancellationToken = default) =>
        await jobs.AnswerAsync(JobKinds.Embed, embeddings.Of(new EmbeddingParameters(file)
        {
            Pictures = pictures ?? [],
            Texts = texts ?? [],
            Model = model
        }), ImageryToolJson.Default.EmbeddingResult, wait, cancellationToken);
}
