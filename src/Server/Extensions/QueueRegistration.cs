using System.Diagnostics.CodeAnalysis;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Application.Queue;
using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Extensions;

/// <summary>The queue of work and how a kind of work joins it.</summary>
internal static class QueueRegistration
{
    extension(IServiceCollection services)
    {
        /// <summary>The queue, the file it is kept in, its worker and what clears away the expired.</summary>
        public IServiceCollection AddLine()
        {
            services.AddSingleton<Database>();
            services.AddSingleton<TaskJson>();
            services.AddSingleton<WorkStore>();
            services.AddSingleton<IWorkStore>(provider => provider.GetRequiredService<WorkStore>());
            services.AddSingleton<WorkQueue>();
            services.AddHostedService<Worker>();
            services.AddHostedService<ExpiredWorkCleaner>();

            return services;
        }

        /// <summary>Lets the queue take, keep and do tasks of one kind.</summary>
        /// <param name="name">The word its tasks are kept under; it stays as it is for good.</param>
        public IServiceCollection AddKindOfWork<TTask, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TWork>(string name)
            where TTask : WorkTask
            where TWork : WorkHandler<TTask>
        {
            services.AddSingleton(new TaskName(name, typeof(TTask)));
            services.AddSingleton<IWorkHandler, TWork>();

            return services;
        }
    }
}
