using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Access;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Cutouts;
using Snail.Imagery.Server.Drawings;
using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Enlargements;
using Snail.Imagery.Server.Line;
using Snail.Imagery.Server.Models;
using Snail.Imagery.Server.Pictures;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Extensions;

/// <summary>The parts of the server and its addresses.</summary>
internal static class ServerRegistration
{
    private const long MostBodyBytes = 128 * 1024;

    extension(IServiceCollection services)
    {
        /// <summary>The line and its worker, the models and who may ask, as the settings name them.</summary>
        public IServiceCollection AddImageryServer(IConfiguration configuration)
        {
            services.AddOptions<ServerSettings>().Bind(configuration.GetSection(ServerSettings.SectionName)).ValidateOnStart();
            services.AddSingleton<IValidateOptions<ServerSettings>, ServerSettingsValidation>();
            services.Configure<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>(options => options.Limits.MaxRequestBodySize = MostBodyBytes);

            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton<IPaintEngine, MfluxEngine>();
            services.TryAddSingleton<ICutoutEngine, OnnxEngine>();
            services.TryAddSingleton<IEnlargingEngine, MfluxEngine>();
            services.AddSingleton<ClientKeys>();
            services.AddSingleton<ModelShelf>();
            services.TryAddSingleton<IWeightSource, HuggingFaceHub>();
            services.AddSingleton<ModelDesk>();
            services.AddSingleton<PictureFolders>();
            services.AddSingleton<LineStore>();
            services.AddSingleton<Changes>();
            services.AddSingleton<LineDesk>();
            services.AddSingleton<Painter>();
            services.AddSingleton<Cutter>();
            services.AddSingleton<Enlarger>();
            services.AddHostedService<Worker>();
            services.AddHostedService<Installer>();
            services.AddHostedService<Sweeper>();

            return services;
        }
    }

    extension(WebApplication app)
    {
        /// <summary>The middleware in its order, then every address.</summary>
        /// <remarks>The settings are read first: refused here they are one line for the operator, refused by the starting host a trace.</remarks>
        /// <exception cref="OptionsValidationException">The settings cannot work.</exception>
        public WebApplication UseImageryServer()
        {
            _ = app.Services.GetRequiredService<IOptions<ServerSettings>>().Value;

            app.UseExceptionHandler(failed => failed.Run(context => Refusals.Unforeseen.ToResult().ExecuteAsync(context)));
            app.UseRouting();
            app.UseMiddleware<KeyCheck>();

            app.MapDrawings();
            app.MapCutouts();
            app.MapEnlargements();
            app.MapModels();
            app.MapGet("/status", Status);
            app.MapGet("/health", () => TypedResults.Text("ok")).AllowAnonymous();
            app.MapFallback(() => Refusals.NoAddress.ToResult());

            return app;
        }
    }

    private static IResult Status(Caller caller, LineStore store, PictureFolders pictures, IPaintEngine engine)
    {
        ImageryStatus status = new()
        {
            Version = typeof(ServerRegistration).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0],
            Client = caller.Name,
            Engine = engine.Version,
            IsBusy = store.CountIn(WorkState.Running) > 0,
            Waiting = store.CountIn(WorkState.Waiting),
            FreeBytes = pictures.FreeBytes
        };

        return TypedResults.Json(status, ServerJson.Default.ImageryStatus);
    }
}
