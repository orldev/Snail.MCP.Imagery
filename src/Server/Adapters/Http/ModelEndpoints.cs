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
            endpoints.MapGet("/models", (ModelRegistry registry) => TypedResults.Json(registry.All(), ServerJson.Default.IReadOnlyListImageryModel));
            endpoints.MapPost("/models", AddAsync);
            endpoints.MapGet($"/models/{ModelRegistry.UnlistedName}", (ModelRegistry registry) => TypedResults.Json(registry.Unlisted(), ServerJson.Default.IReadOnlyListUnlistedModel));
            endpoints.MapGet("/models/{name}", FindAsync);
            endpoints.MapPut("/models/{name}", Install);
            endpoints.MapDelete("/models/{name}", RemoveAsync);

            return endpoints;
        }
    }

    private static async Task<IResult> FindAsync(string name, string? wait, ModelRegistry registry, ModelCatalog catalog, CancellationToken cancellationToken)
    {
        if (Waits.Of(wait) is not { } limit)
            return Waits.ProblemOf(wait).ToResult();

        ImageryModel? model = await registry.FindSettledAsync(name, limit, cancellationToken);

        return model is null ? Refusals.NoModel(name, catalog.Names).ToResult() : TypedResults.Json(model, ServerJson.Default.ImageryModel);
    }

    private static async Task<IResult> AddAsync(HttpRequest request, Caller caller, ModelAdder adder, ModelRegistry registry, CancellationToken cancellationToken)
    {
        if (!caller.CanManageModels)
            return HttpRefusals.NoModelManagement.ToResult();

        (ModelAddition? addition, HttpRefusal? unread) = await SentAddition.ReadAsync(request, cancellationToken);

        if (addition is null)
            return unread!.ToResult();

        AddResult added = await adder.AddAsync(addition, cancellationToken);

        return added.Model is null
            ? added.Refusal!.ToResult()
            : TypedResults.Json(registry.Find(added.Model.Name), ServerJson.Default.ImageryModel, statusCode: added.IsNew ? StatusCodes.Status201Created : StatusCodes.Status200OK);
    }

    private static IResult Install(string name, Caller caller, ModelRegistry registry)
    {
        if (!caller.CanManageModels)
            return HttpRefusals.NoModelManagement.ToResult();

        InstallResult installed = registry.Install(caller.Name, name);

        return installed.Model is null
            ? installed.Refusal!.ToResult()
            : TypedResults.Json(installed.Model, ServerJson.Default.ImageryModel, statusCode: installed.IsNew ? StatusCodes.Status202Accepted : StatusCodes.Status200OK);
    }

    private static async Task<IResult> RemoveAsync(string name, string? evenIfUsed, Caller caller, ModelRegistry registry)
    {
        if (!caller.CanManageModels)
            return HttpRefusals.NoModelManagement.ToResult();

        if (!bool.TryParse(evenIfUsed ?? bool.FalseString, out bool isInsisting))
            return Refusals.Arguments($"evenIfUsed is '{evenIfUsed}'.", "It is true or false.").ToResult();

        ImageryError? refused = await registry.RemoveAsync(caller.Name, name, isInsisting);

        return refused?.ToResult() ?? TypedResults.NoContent();
    }
}
