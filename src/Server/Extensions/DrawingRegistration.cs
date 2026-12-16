using Microsoft.Extensions.DependencyInjection.Extensions;
using Snail.Imagery.Server.Adapters.Mflux;
using Snail.Imagery.Server.Application.Drawings;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Drawings;

namespace Snail.Imagery.Server.Extensions;

/// <summary>Drawings as a kind of work.</summary>
internal static class DrawingRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>Drawing from words and from photos, by mflux.</summary>
        public IServiceCollection AddDrawings()
        {
            services.TryAddSingleton<IDrawingEngine, MfluxEngine>();
            services.AddKindOfWork<DrawingTask, DrawingHandler>("drawing");

            return services;
        }
    }
}
