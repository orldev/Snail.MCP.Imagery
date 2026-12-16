using System.Reflection;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/status and /health: how the server is, for a client and for whoever keeps it running.</summary>
internal static class StatusEndpoints
{
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of the server's own state.</summary>
        public IEndpointRouteBuilder MapStatus()
        {
            endpoints.MapGet("/status", Status);
            endpoints.MapGet("/health", () => TypedResults.Text("ok")).AllowAnonymous();

            return endpoints;
        }
    }

    private static IResult Status(Caller caller, IWorkStore store, IPictureFolders pictures, IDrawingEngine engine)
    {
        ImageryStatus status = new()
        {
            Version = typeof(StatusEndpoints).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0],
            Client = caller.Name,
            Engine = engine.Version,
            IsBusy = store.CountIn(WorkState.Running) > 0,
            Waiting = store.CountIn(WorkState.Waiting),
            FreeBytes = pictures.FreeBytes
        };

        return TypedResults.Json(status, ServerJson.Default.ImageryStatus);
    }
}
