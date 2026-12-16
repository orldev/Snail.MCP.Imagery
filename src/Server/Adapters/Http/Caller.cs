namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>The client a request came from.</summary>
/// <param name="Name">Its name in the settings.</param>
/// <param name="CanManageModels">Whether it may download and delete models.</param>
internal sealed record Caller(string Name, bool CanManageModels)
{
    /// <summary>Hands the caller the middleware found to an endpoint that asks for one.</summary>
    public static ValueTask<Caller?> BindAsync(HttpContext context) => ValueTask.FromResult(context.Features.Get<Caller>());
}
