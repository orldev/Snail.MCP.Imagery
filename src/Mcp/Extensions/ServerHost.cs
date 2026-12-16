using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Snail.MCP.Imagery.Configuration;
using Snail.MCP.Imagery.Embeddings;
using Snail.Sdk.Mcp.Hosting;
using Snail.Toolkit.Imagery.Extensions;

namespace Snail.MCP.Imagery.Extensions;

/// <summary>The server as a running host, on the transport it was made for.</summary>
public static class ServerHost
{
    /// <summary>Runs the server until the client or the system ends it.</summary>
    /// <remarks>
    /// A setting the operator got wrong is a <see cref="Snail.Sdk.Mcp.Hosting.StartRefusedException"/>, which the
    /// program writes to stderr as one line and exits with 1: thrown on, it was a crash with a trace and exit code 134.
    /// </remarks>
    /// <exception cref="Snail.Sdk.Mcp.Hosting.StartRefusedException">A setting holds what it cannot mean, or would open the endpoint beyond its reach.</exception>
    public static Task RunAsync(string[] args)
    {
        ImagerySettings settings = ImagerySettings.Read();
        HostApplicationBuilder builder = McpHost.CreateBuilder(args);

        builder.Logging.AddFilter("System.Net.Http.HttpClient", LogLevel.Warning);
        builder.Services.AddImageryConnection(settings);
        builder.Services.AddMcpServer(ServerRegistration.Describe).ExplainFailures().WithStdioServerTransport().WithServerTools();

        return builder.Build().RunAsync();
    }

    extension(IServiceCollection services)
    {
        /// <summary>The Imagery server the tools ask and the memory of what it made, when <paramref name="settings"/> name one.</summary>
        private IServiceCollection AddImageryConnection(ImagerySettings settings)
        {
            services.AddSingleton(settings);

            if (!settings.HasServer)
                return services;

            services.AddSingleton(provider => new VectorMemory(
                Path.Combine(ServerFolders.DataDirectory(ImagerySettings.Name), "vectors"),
                TimeProvider.System,
                provider.GetRequiredService<ILogger<VectorMemory>>()));
            services.AddSingleton<PictureVectors>();

            return services.AddImagery(options =>
            {
                options.Address = settings.Address;
                options.ApiKey = settings.ApiKey;
            });
        }
    }
}
