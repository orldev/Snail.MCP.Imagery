using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Lets a request through when it carries a known key, or when its endpoint allows anybody.</summary>
internal sealed class KeyCheck(RequestDelegate next, ClientKeys keys)
{
    /// <summary>Lets the request on when it carries the key of a client, or its address needs none; answers 401 otherwise.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return next(context);

        Caller? caller = KeyOf(context.Request) is { Length: > 0 } key ? keys.OwnerOf(key) : null;

        if (caller is null)
            return HttpRefusals.NoKey.ToResult().ExecuteAsync(context);

        context.Features.Set(caller);

        return next(context);
    }

    private static string? KeyOf(HttpRequest request) =>
        AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out AuthenticationHeaderValue? header)
        && string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
}
