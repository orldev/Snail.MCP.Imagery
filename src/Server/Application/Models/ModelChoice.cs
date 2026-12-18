using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>The model a request is done with: the one it names, or the usual one of its purpose.</summary>
/// <param name="catalog">The models built in and added.</param>
/// <param name="settings">Which model of each purpose is the usual one.</param>
internal sealed class ModelChoice(ModelCatalog catalog, IOptions<ServerSettings> settings)
{
    /// <summary>The model of <paramref name="name"/>, or the usual one of <paramref name="purpose"/> when there is no name.</summary>
    /// <remarks>The rules of the request were checked first: they refuse a name the catalog does not hold for this purpose.</remarks>
    public KnownModel For(string? name, ModelPurpose purpose) => catalog.Find(name ?? settings.Value.DefaultFor(purpose))!;
}
