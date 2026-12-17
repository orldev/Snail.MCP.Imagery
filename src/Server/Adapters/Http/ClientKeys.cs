using System.Security.Cryptography;
using System.Text;
using Snail.Imagery.Server.Configuration;

namespace Snail.Imagery.Server.Adapters.Http;

/// <summary>Whose key a request carries.</summary>
internal sealed class ClientKeys(LiveSettings live)
{
    /// <summary>The client <paramref name="key"/> belongs to; null when it is nobody's.</summary>
    /// <remarks>The lookup is by hash, so its time says nothing about a key that is nearly right.</remarks>
    public Caller? OwnerOf(string key)
    {
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
        ClientSettings? owner = live.Clients.FirstOrDefault(client => string.Equals(client.KeyHash, hash, StringComparison.OrdinalIgnoreCase));

        return owner is null ? null : new Caller(owner.Name, owner.CanManageModels);
    }
}
