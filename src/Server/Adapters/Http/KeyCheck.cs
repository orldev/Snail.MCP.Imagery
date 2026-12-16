using System.Net.Http.Headers;
using Microsoft.AspNetCore.Authorization;
using Snail.Imagery.Server.Domain;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Lets a request through when it carries a known key, or when its endpoint allows anybody.</summary>
internal sealed class KeyCheck(RequestDelegate next, ClientKeys keys)
{
    /// <summary>Runs the check for one request.</summary>
    public Task InvokeAsync(HttpContext context)
    {
        if (context.GetEndpoint()?.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            return next(context);

        Caller? caller = KeyOf(context.Request) is { Length: > 0 } key ? keys.OwnerOf(key) : null;

        if (caller is null)
            return Refusals.NoKey.ToResult().ExecuteAsync(context);

        context.Features.Set(caller);

        return next(context);
    }

    private static string? KeyOf(HttpRequest request) =>
        AuthenticationHeaderValue.TryParse(request.Headers.Authorization, out AuthenticationHeaderValue? header)
        && string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            ? header.Parameter
            : null;
}
