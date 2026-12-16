using Snail.Imagery.Server.Application.Models;
using Snail.Imagery.Server.Domain;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>/models: what the server can run, who uses it, and bringing models in and out.</summary>
internal static class ModelEndpoints
{
    extension(IEndpointRouteBuilder endpoints)
    {
        /// <summary>The addresses of models.</summary>
        public IEndpointRouteBuilder MapModels()
        {
            endpoints.MapGet("/models", (ModelDesk desk) => TypedResults.Json(desk.All(), ServerJson.Default.IReadOnlyListImageryModel));
            endpoints.MapGet("/models/{name}", FindAsync);
            endpoints.MapPut("/models/{name}", Install);
            endpoints.MapDelete("/models/{name}", RemoveAsync);

            return endpoints;
        }
    }

    private static async Task<IResult> FindAsync(string name, string? wait, ModelDesk desk, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        ImageryModel? model = await desk.FindSettledAsync(name, limit, cancellationToken);

        return model is null ? Refusals.NoModel(name).ToResult() : TypedResults.Json(model, ServerJson.Default.ImageryModel);
    }

    private static IResult Install(string name, Caller caller, ModelDesk desk)
    {
        if (!caller.CanManageModels)
            return Refusals.NoModelManagement.ToResult();

        Ordered ordered = desk.Order(caller.Name, name);

        return ordered.Model is null
            ? ordered.Refusal!.ToResult()
            : TypedResults.Json(ordered.Model, ServerJson.Default.ImageryModel, statusCode: ordered.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
    }

    private static async Task<IResult> RemoveAsync(string name, string? evenIfUsed, Caller caller, ModelDesk desk)
    {
        if (!caller.CanManageModels)
            return Refusals.NoModelManagement.ToResult();

        if (!bool.TryParse(evenIfUsed ?? bool.FalseString, out bool isInsisting))
            return Refusals.Arguments($"evenIfUsed is '{evenIfUsed}'.", "It is true or false.").ToResult();

        ImageryRefusal? refused = await desk.RemoveAsync(caller.Name, name, isInsisting);

        return refused?.ToResult() ?? TypedResults.NoContent();
    }
}
