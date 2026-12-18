using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Http;
using Snail.Imagery.Server.Adapters.Pictures;
using Snail.Imagery.Server.Application;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain;

namespace Snail.Imagery.Server.Extensions;

/// <summary>The parts of the server and its addresses.</summary>
internal static class ServerRegistration
{
    private const long MaxBodyBytes = 128 * 1024;

    extension(IServiceCollection services)
    {
        /// <summary>The queue and its worker, the models and who may ask, as the settings name them.</summary>
        public IServiceCollection AddImageryServer(IConfiguration configuration)
        {
            services.AddOptions<ServerSettings>().Bind(configuration.GetSection(ServerSettings.SectionName)).ValidateOnStart();
            services.AddSingleton<IValidateOptions<ServerSettings>, ServerSettingsValidation>();
            services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = MaxBodyBytes);

            services.TryAddSingleton(TimeProvider.System);
            services.AddSingleton<ChangeSignal>();
            services.AddSingleton<MemoryGate>();
            services.AddSingleton<LiveSettings>();
            services.AddHostedService<SettingsWatcher>();
            services.AddSingleton<ClientKeys>();
            services.AddSingleton<IPictureFolders, PictureFolders>();

            services.AddLine();
            services.AddModels();
            services.AddDrawings();
            services.AddCutouts();
            services.AddEnlargements();
            services.AddEmbeddings();

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>The middleware in its order, then every address.</summary>
        /// <remarks>The settings are read first: refused here they are one line for the operator, refused by the starting host a trace.</remarks>
        /// <exception cref="OptionsValidationException">The settings cannot work.</exception>
        /// <exception cref="StartRefusedException">A setting holds a value its type cannot.</exception>
        public WebApplication UseImageryServer()
        {
            app.ReadSettings();

            app.UseExceptionHandler(failed => failed.Run(context => Refusals.Unforeseen.ToResult().ExecuteAsync(context)));
            app.UseRouting();
            app.UseMiddleware<KeyCheck>();

            app.MapDrawings();
            app.MapCutouts();
            app.MapEnlargements();
            app.MapEmbeddings();
            app.MapModels();
            app.MapStatus();
            app.MapFallback(() => new HttpRefusal(StatusCodes.Status404NotFound, HttpRefusals.NoAddress).ToResult());

            return app;
        }

        /// <remarks>The binder says a value of the wrong type with an <see cref="InvalidOperationException"/> naming the setting, and nothing else is done here.</remarks>
        private void ReadSettings()
        {
            try
            {
                _ = app.Services.GetRequiredService<IOptions<ServerSettings>>().Value;
            }
            catch (InvalidOperationException unbound)
            {
                throw new StartRefusedException($"The settings cannot be read: {unbound.Message}");
            }
        }
    }
}
