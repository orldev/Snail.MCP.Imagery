using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>Where models are published.</summary>
internal interface IModelHub
{
    /// <summary>What the hub says of a repository at <paramref name="revision"/>, the newest when null; or why it says nothing.</summary>
    Task<(HubModel? Model, ImageryRefusal? Refusal)> FindAsync(string repository, string? revision, CancellationToken cancellationToken);
}
