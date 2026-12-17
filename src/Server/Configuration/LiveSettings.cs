using Microsoft.Extensions.Options;

namespace Snail.Imagery.Server.Configuration;

/// <summary>The settings that change while the server works: who may ask, and who runs the same weights past it.</summary>
/// <remarks>Every other setting holds from the start to the end: folders and limits must not change under work that is going on.</remarks>
internal sealed class LiveSettings(IOptions<ServerSettings> settings)
{
    private volatile ServerSettings _latest = settings.Value;

    /// <summary>The clients that may ask now.</summary>
    public IReadOnlyList<ClientSettings> Clients => _latest.Clients;

    /// <summary>The programs that run the same weights past the server now.</summary>
    public IReadOnlyList<NeighbourSettings> Neighbours => _latest.Neighbours;

    /// <summary>Takes the clients and the neighbours of <paramref name="latest"/>, which passed the validation.</summary>
    public void Take(ServerSettings latest) => _latest = latest;
}
