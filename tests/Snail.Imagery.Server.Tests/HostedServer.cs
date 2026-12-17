using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Application.Ports;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Tests;

/// <summary>The whole server in memory over a folder of its own, with an engine the test holds.</summary>
internal sealed class HostedServer(ServerFolder folder, IDrawingEngine engine, params (string Name, string Value)[] settings) : WebApplicationFactory<Program>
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
    public IModelSource? Weights { get; init; }

    /// <summary>What says which models are published; huggingface.co when null.</summary>
    public IModelHub? Hub { get; init; }

    /// <summary>What cuts; the real one over the folder's networks when null.</summary>
    public ICutoutEngine? CutoutEngine { get; init; }

    /// <summary>What makes pictures larger; the real one over the folder's programs when null.</summary>
    public IEnlargementEngine? EnlargementEngine { get; init; }

    /// <summary>What turns pictures into vectors; the real one over the folder's networks when null.</summary>
    public IEmbeddingEngine? EmbeddingEngine { get; init; }

    /// <summary>The clock of the server; the one of the system when null.</summary>
    public TimeProvider? Time { get; init; }

    /// <summary>What keeps the queue and the usage of models, made over the real store; the real one alone when null.</summary>
    public Func<WorkStore, FailingStore>? Store { get; init; }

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

        if (CutoutEngine is not null)
            builder.ConfigureServices(services => services.AddSingleton(CutoutEngine));

        if (EnlargementEngine is not null)
            builder.ConfigureServices(services => services.AddSingleton(EnlargementEngine));

        if (EmbeddingEngine is not null)
            builder.ConfigureServices(services => services.AddSingleton(EmbeddingEngine));

        if (Time is not null)
            builder.ConfigureServices(services => services.AddSingleton(Time));

        if (Hub is not null)
            builder.ConfigureServices(services => services.AddSingleton(Hub));

        if (Weights is not null)
            builder.ConfigureServices(services => services.AddSingleton(Weights));

        if (Store is not null)
        {
            builder.ConfigureServices(services => services
                .AddSingleton(provider => Store(provider.GetRequiredService<WorkStore>()))
                .AddSingleton<IWorkStore>(provider => provider.GetRequiredService<FailingStore>())
                .AddSingleton<IModelUsageStore>(provider => provider.GetRequiredService<FailingStore>()));
        }
    }

    /// <summary>What the settings hold of a key.</summary>
    public static string HashOf(string key) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)));
}
