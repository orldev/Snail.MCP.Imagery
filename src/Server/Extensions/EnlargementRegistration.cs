using Microsoft.Extensions.DependencyInjection.Extensions;
using Snail.Imagery.Server.Adapters.Mflux;
using Snail.Imagery.Server.Application.Enlargements;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Enlargements;

namespace Snail.Imagery.Server.Extensions;

/// <summary>Enlargements as a kind of work.</summary>
internal static class EnlargementRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>Making pictures larger, by mflux.</summary>
        public IServiceCollection AddEnlargements()
        {
            services.TryAddSingleton<IEnlargementEngine, MfluxEngine>();
            services.AddKindOfWork<EnlargementTask, EnlargementHandler>("enlargement");

            return services;
        }
    }
}
