using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Snail.MCP.Imagery.Adapters.Cache;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Adapters.History;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Batches;
using Snail.MCP.Imagery.Application.Cutouts;
using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.MCP.Imagery.Application.Enlargements;
using Snail.MCP.Imagery.Application.History;
using Snail.MCP.Imagery.Application.Models;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting;
using Snail.Toolkit.Imagery.History;

namespace Snail.MCP.Imagery.Extensions;

/// <summary>What the tools delegate to: the work of every kind, the files of this machine, its history and its cache of vectors.</summary>
internal static class WorkRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>The work of every tool.</summary>
        /// <remarks>Made anew for each call, as the client of the Imagery server is: one held on to would keep its connections for good.</remarks>
        public IServiceCollection AddWork()
        {
            services.AddLocalFiles();
            services.AddHistory();
            services.AddTransient<ServerCheck>();
            services.AddTransient<DrawingJobs>();
            services.AddTransient<CutoutJobs>();
            services.AddTransient<EnlargementJobs>();
            services.AddTransient<BatchJobs>();
            services.AddTransient<DrawingBatchJobs>();
            services.AddTransient<SearchJobs>();
            services.AddTransient<EmbeddingJobs>();
            services.AddTransient<HistoryOperations>();
            services.AddTransient<ModelOperations>();
            services.AddTransient<JobCancellation>();

            return services;
        }

        /// <remarks>The client of the Imagery server finds the store by its interface and writes all finished work into it.</remarks>
        private IServiceCollection AddHistory()
        {
            services.AddSingleton(provider => new HistoryStore(
                Path.Combine(ServerFolders.DataDirectory(ImagerySettings.Name), "history"),
                provider.GetRequiredService<ILogger<HistoryStore>>()));
            services.AddSingleton<IHistoryStore>(provider => provider.GetRequiredService<HistoryStore>());
            services.AddSingleton<IWorkHistory>(provider => provider.GetRequiredService<HistoryStore>());

            return services;
        }

        private IServiceCollection AddLocalFiles()
        {
            services.AddSingleton<ILocalFiles, LocalFiles>();
            services.AddSingleton<IVectorCache>(provider => new VectorCache(
                Path.Combine(ServerFolders.DataDirectory(ImagerySettings.Name), "vectors"),
                provider.GetRequiredService<ILocalFiles>(),
                TimeProvider.System,
                provider.GetRequiredService<ILogger<VectorCache>>()));
            services.AddSingleton<PictureEmbedder>();

            return services;
        }
    }
}
