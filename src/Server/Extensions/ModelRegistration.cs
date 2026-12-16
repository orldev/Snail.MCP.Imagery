using Microsoft.Extensions.DependencyInjection.Extensions;
using Snail.Imagery.Server.Adapters.HuggingFace;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Application.Ports;

namespace Snail.Imagery.Server.Extensions;

/// <summary>The models: where their weights lie, what brings them and who used them.</summary>
internal static class ModelRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>The storage of weights, the hub they come from, the registry they are asked for in and the installer.</summary>
        public IServiceCollection AddModels()
        {
            services.AddSingleton<ModelStorage>();
            services.AddSingleton<IModelStorage>(provider => provider.GetRequiredService<ModelStorage>());
            services.AddSingleton<IModelUsageStore>(provider => provider.GetRequiredService<WorkStore>());
            services.TryAddSingleton<IModelSource, HuggingFaceHub>();
            services.AddSingleton<ModelRegistry>();
            services.AddHostedService<Installer>();

            return services;
        }
    }
}
