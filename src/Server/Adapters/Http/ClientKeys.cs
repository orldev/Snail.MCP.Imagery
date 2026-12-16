using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Whose key a request carries.</summary>
internal sealed class ClientKeys(IOptions<ServerSettings> settings)
{
    private readonly Dictionary<string, Caller> _callers =
        settings.Value.Clients.ToDictionary(client => client.KeyHash, client => new Caller(client.Name, client.CanManageModels), StringComparer.OrdinalIgnoreCase);

    /// <summary>The client <paramref name="key"/> belongs to; null when it is nobody's.</summary>
    /// <remarks>The lookup is by hash, so its time says nothing about a key that is nearly right.</remarks>
    public Caller? OwnerOf(string key)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));

        return _callers.GetValueOrDefault(hash);
    }
}
