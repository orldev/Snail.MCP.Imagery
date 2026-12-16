using System.Diagnostics.CodeAnalysis;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Line;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Line;

namespace Snail.Imagery.Server.Extensions;

/// <summary>The line of work and how a kind of work joins it.</summary>
internal static class LineRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>The line, the file it is kept in, its worker and its sweeper.</summary>
        public IServiceCollection AddLine()
        {
            services.AddSingleton<TaskJson>();
            services.AddSingleton<LineStore>();
            services.AddSingleton<ILineStore>(provider => provider.GetRequiredService<LineStore>());
            services.AddSingleton<LineDesk>();
            services.AddHostedService<Worker>();
            services.AddHostedService<Sweeper>();

            return services;
        }

        /// <summary>Lets the line take, keep and do tasks of one kind.</summary>
        /// <param name="name">The word its tasks are kept under; it stays as it is for good.</param>
        public IServiceCollection AddKindOfWork<TTask, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWork>(string name)
            where TTask : WorkTask
            where TWork : KindOfWork<TTask>
        {
            services.AddSingleton(new TaskName(name, typeof(TTask)));
            services.AddSingleton<IKindOfWork, TWork>();

            return services;
        }
    }
}
