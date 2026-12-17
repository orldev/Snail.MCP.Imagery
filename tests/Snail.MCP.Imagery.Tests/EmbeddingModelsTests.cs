using Snail.MCP.Imagery.Application.Embeddings;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tests;

/// <summary>Which model makes the vectors of a call.</summary>
public sealed class EmbeddingModelsTests
{
    /// <summary>No name and no usual model: the refusal says there is none, not that a model of no name is missing.</summary>
    [Fact]
    public async Task FindAsync_WithoutANameWhenNoModelIsUsual_SaysThereIsNoUsualOne()
    {
        string? error = (await EmbeddingModels.FindAsync(new Models(), null, CancellationToken.None)).Error;

        Assert.Equal("The server has no usual model that makes vectors.", error);
    }

    /// <summary>A server whose one model that makes vectors is not the usual one.</summary>
    private sealed class Models : IModels
    {
        public Task<IReadOnlyList<ImageryModel>> GetAllAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ImageryModel>>([new ImageryModel { Name = "siglip2", Title = "SigLIP 2", Purpose = ModelPurpose.Embedding, License = "apache-2.0", IsInstalled = true, IsDefault = false, Bytes = 1, Revision = "r1" }]);

        public Task<ImageryModel?> FindAsync(string name, TimeSpan wait = default, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ImageryModel> AddAsync(ModelAddition addition, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ImageryModel> InstallAsync(string name, IProgress<ImageryModel>? progress = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<ImageryModel> StartInstallingAsync(string name, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<bool> TryRemoveAsync(string name, bool keepFiles = false, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<IReadOnlyList<UnlistedModel>> GetUnlistedAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
