using Microsoft.Extensions.DependencyInjection.Extensions;
using Snail.Imagery.Server.Adapters.Onnx;
using Snail.Imagery.Server.Application.Embeddings;
using Snail.Imagery.Server.Application.Ports;

namespace Snail.Imagery.Server.Extensions;

/// <summary>Embeddings, which are no kind of work of the queue.</summary>
internal static class EmbeddingRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>Turning pictures into vectors, by ONNX Runtime.</summary>
        public IServiceCollection AddEmbeddings()
        {
            services.TryAddSingleton<IEmbeddingEngine, OnnxEngine>();
            services.AddSingleton<EmbeddingQueue>();

            return services;
        }
    }
}
