using System.Reflection;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>What the server says about itself to a client with a key.</summary>
public sealed class StatusTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    /// <summary>Every build was 0.1.0, and nobody could tell which one was installed: the commit is part of the version now.</summary>
    [Fact]
    public async Task GetStatus_OfABuild_CarriesItsWholeVersion()
    {
        await using HostedServer server = new(_folder, new HeldDrawingEngine());
        string? built = typeof(KnownModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        ImageryStatus status = await server.Client().GetStatusAsync();

        Assert.Equal(built, status.Version);
    }
}
