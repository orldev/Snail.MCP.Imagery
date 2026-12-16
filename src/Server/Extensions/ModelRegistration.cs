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
        /// <summary>The shelf of weights, the hub they come from, the desk they are asked for at and the installer.</summary>
        public IServiceCollection AddModels()
        {
            services.AddSingleton<ModelShelf>();
            services.AddSingleton<IModelShelf>(provider => provider.GetRequiredService<ModelShelf>());
            services.AddSingleton<IModelBook>(provider => provider.GetRequiredService<LineStore>());
            services.TryAddSingleton<IWeightSource, HuggingFaceHub>();
            services.AddSingleton<ModelDesk>();
            services.AddHostedService<Installer>();

            return services;
        }
    }
}
