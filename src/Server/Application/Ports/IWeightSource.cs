using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Ports;

/// <summary>What brings weights to this Mac and takes them away.</summary>
internal interface IWeightSource
{
    /// <summary>Downloads the weights of a model; null when they are there, or why they are not. Cancelling stops the download.</summary>
    Task<ImageryRefusal?> DownloadAsync(KnownModel model, CancellationToken cancellationToken);

    /// <summary>Deletes everything the cache holds of a model, but not what another model shares; null when it is gone, or why it is not.</summary>
    Task<ImageryRefusal?> RemoveAsync(KnownModel model, CancellationToken cancellationToken);
}
