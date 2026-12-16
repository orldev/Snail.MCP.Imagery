using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Snail.MCP.Imagery.Adapters.Cache;
using Snail.MCP.Imagery.Adapters.Files;
using Snail.MCP.Imagery.Application;
using Snail.MCP.Imagery.Application.Cutouts;
using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Application.Embeddings;
using Snail.MCP.Imagery.Application.Enlargements;
using Snail.MCP.Imagery.Application.Models;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Configuration;
using Snail.Sdk.Mcp.Hosting;

namespace Snail.MCP.Imagery.Extensions;

/// <summary>What the tools delegate to: the work of every kind, the files of this machine and the cache of vectors.</summary>
internal static class WorkRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>The work of every tool.</summary>
        /// <remarks>Made anew for each call, as the client of the Imagery server is: one held on to would keep its connections for good.</remarks>
        public IServiceCollection AddWork()
        {
            services.AddLocalFiles();
            services.AddTransient<ServerCheck>();
            services.AddTransient<DrawingJobs>();
            services.AddTransient<CutoutJobs>();
            services.AddTransient<EnlargementJobs>();
            services.AddTransient<SearchJobs>();
            services.AddTransient<EmbeddingJobs>();
            services.AddTransient<ModelOperations>();
            services.AddTransient<JobCancellation>();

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
