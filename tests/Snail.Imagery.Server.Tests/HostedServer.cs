using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>The whole server in memory over a folder of its own, with an engine the test holds.</summary>
internal sealed class HostedServer(ServerFolder folder, IPaintEngine engine, params (string Name, string Value)[] settings) : WebApplicationFactory<Program>
{
    public const string FolioKey = "folioKey1";

    public const string KeynexKey = "keynexKey1";

    public ImageryClient Client(string key = FolioKey)
    {
        HttpClient http = CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", key);

        return new ImageryClient(http, Options.Create(new ImageryOptions()));
    }

    /// <summary>What brings the weights; the test's own, or hf in the folder's programs when null.</summary>
    public IWeightSource? Weights { get; init; }

    /// <summary>What cuts; the real one over the folder's networks when null.</summary>
    public ICutoutEngine? Cutter { get; init; }

    /// <summary>What makes pictures larger; the real one over the folder's programs when null.</summary>
    public IEnlargingEngine? Enlarger { get; init; }

    public T Part<T>() where T : notnull => Services.GetRequiredService<T>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Imagery:DataFolder", folder.Data);
        builder.UseSetting("Imagery:ModelsFolder", folder.Models);
        builder.UseSetting("Imagery:ProgramsFolder", folder.Programs);
        builder.UseSetting("Imagery:SpareBytes", "0");
        builder.UseSetting("Imagery:Clients:0:Name", "folio");
        builder.UseSetting("Imagery:Clients:0:CanManageModels", "true");
        builder.UseSetting("Imagery:Clients:0:KeyHash", HashOf(FolioKey));
        builder.UseSetting("Imagery:Clients:1:Name", "keynex");
        builder.UseSetting("Imagery:Clients:1:KeyHash", HashOf(KeynexKey));

        foreach ((string name, string value) in settings)
            builder.UseSetting(name, value);

        builder.ConfigureLogging(logging => logging.ClearProviders());
        builder.ConfigureServices(services => services.AddSingleton(engine));

        if (Cutter is not null)
            builder.ConfigureServices(services => services.AddSingleton(Cutter));

        if (Enlarger is not null)
            builder.ConfigureServices(services => services.AddSingleton(Enlarger));

        if (Weights is not null)
            builder.ConfigureServices(services => services.AddSingleton(Weights));
    }

    private static string HashOf(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}

/// <summary>Waiting for what another thread does, with a limit.</summary>
internal static class Eventually
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    public static async Task TrueAsync(Func<bool> condition)
    {
        using CancellationTokenSource limit = new(Limit);

        while (!condition())
            await Task.Delay(10, limit.Token);
    }
}
