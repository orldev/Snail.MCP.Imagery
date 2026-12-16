using Microsoft.Extensions.DependencyInjection.Extensions;
using Snail.Imagery.Server.Adapters.Onnx;
using Snail.Imagery.Server.Application.Cutouts;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Cutouts;

namespace Snail.Imagery.Server.Extensions;

/// <summary>Cutouts as a kind of work.</summary>
internal static class CutoutRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>Cutting things out of pictures, by ONNX Runtime.</summary>
        public IServiceCollection AddCutouts()
        {
            services.TryAddSingleton<ICutoutEngine, OnnxEngine>();
            services.AddKindOfWork<CutoutTask, CutoutHandler>("cutout");

            return services;
        }
    }
}
