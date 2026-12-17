using System.Collections.Concurrent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Configuration;

/// <summary>Clients come and go with the settings file while the server works, and a slip in the file locks nobody out.</summary>
public sealed class SettingsWatcherTests : IDisposable
{
    private readonly ServerFolder _folder = new();

    private string File => Path.Combine(_folder.Root, "settings.json");

    public void Dispose() => _folder.Dispose();

    [Fact]
    public async Task Server_WithAClientAddedToTheFile_AnswersItsKeyWithoutARestart()
    {
        Write(Client("folio", HostedServer.FolioKey));
        await using HostedServer server = new(_folder, new HeldDrawingEngine(), (SettingsFile.Variable, File));
        ImageryClient added = server.Client("cookbookKey1");

        await Assert.ThrowsAnyAsync<ImageryException>(() => added.GetStatusAsync());
        Write(Client("folio", HostedServer.FolioKey), Client("cookbook", "cookbookKey1"));
        await Eventually.TrueAsync(() => server.Part<LiveSettings>().Clients.Any(client => client.Name == "cookbook"));

        Assert.Equal("cookbook", (await added.GetStatusAsync()).Client);
        Assert.Equal("folio", (await server.Client().GetStatusAsync()).Client);
    }

    [Fact]
    public async Task Server_WithAClientRemovedFromTheFile_RefusesItsKeyAndGoesOnWithItsWork()
    {
        HeldDrawingEngine engine = new(isHolding: true);
        Write(Client("folio", HostedServer.FolioKey), Client("keynex", HostedServer.KeynexKey));
        await using HostedServer server = new(_folder, engine, (SettingsFile.Variable, File));
        ImageryClient removed = server.Client(HostedServer.KeynexKey);

        await removed.Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "a lemon" });
        await Eventually.TrueAsync(() => engine.Begun.Count == 1);
        Write(Client("folio", HostedServer.FolioKey));
        await Eventually.TrueAsync(() => server.Part<LiveSettings>().Clients.Count == 1);

        await Assert.ThrowsAnyAsync<ImageryException>(() => removed.GetStatusAsync());
        Assert.True((await server.Client().GetStatusAsync()).IsBusy);
        engine.LetGo();
        await IdleAsync(server.Client());
        Assert.Empty(engine.Stopped);
    }

    [Fact]
    public async Task Watcher_WithNeighboursChanged_TakesThem()
    {
        Write(Client("folio", "key1"));
        await using Watched watched = await Watched.StartAsync(File);

        Write([Client("folio", "key1")], """{ "Name": "Cookbook", "Models": ["flux2-klein-4b"] }""");
        await Eventually.TrueAsync(() => watched.Live.Neighbours.Count == 1);

        Assert.Equal("Cookbook", watched.Live.Neighbours[0].Name);
    }

    [Theory]
    [InlineData("{ \"Imagery\": { \"Clients\": [ { \"Name\": \"fol")]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{ "Imagery": { "Clients": [ { "Name": "folio", "KeyHash": "key1" } ] } }""")]
    [InlineData("""{ "Imagery": { "Clients": [ { "Name": "folio", "KeyHash": "key1", "CanManageModels": "perhaps" } ] } }""")]
    public async Task Watcher_WithAFileThatCannotBeUsed_KeepsTheClientsAndSaysWhyOnce(string content)
    {
        Write(Client("folio", "key1"));
        await using Watched watched = await Watched.StartAsync(File);

        await System.IO.File.WriteAllTextAsync(File, content);
        await Eventually.TrueAsync(() => !watched.Log.Lines.IsEmpty);
        await watched.LookedAsync(times: 10);

        Assert.Equal("folio", Assert.Single(watched.Live.Clients).Name);
        Assert.Contains("stay as they were", Assert.Single(watched.Log.Lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Watcher_WithTheFileGoneAndBackAgain_KeepsTheClientsAndThenTakesTheNew()
    {
        Write(Client("folio", "key1"));
        await using Watched watched = await Watched.StartAsync(File);

        System.IO.File.Delete(File);
        await watched.LookedAsync(times: 5);
        Assert.Single(watched.Live.Clients);

        Write(Client("folio", "key1"), Client("cookbook", "key2"));
        await Eventually.TrueAsync(() => watched.Live.Clients.Count == 2);
    }

    /// <summary>The way most editors and scripts save: a new file takes the place of the old one, here with an older time.</summary>
    [Fact]
    public async Task Watcher_WithAnOlderFileMovedOverIt_TakesIt()
    {
        Write(Client("folio", "key1"));
        await using Watched watched = await Watched.StartAsync(File);
        string other = Path.Combine(_folder.Root, "other.json");

        await System.IO.File.WriteAllTextAsync(other, Settings([Client("folio", "key1"), Client("cookbook", "key2")]));
        System.IO.File.SetLastWriteTimeUtc(other, DateTime.UtcNow.AddDays(-1));
        System.IO.File.Move(other, File, overwrite: true);

        await Eventually.TrueAsync(() => watched.Live.Clients.Count == 2);
    }

    [Fact]
    public async Task Watcher_WithAnUnchangedFile_SaysNothing()
    {
        Write(Client("folio", "key1"));
        await using Watched watched = await Watched.StartAsync(File);

        await watched.LookedAsync(times: 10);

        Assert.Empty(watched.Log.Lines);
    }

    private static async Task IdleAsync(ImageryClient client)
    {
        using CancellationTokenSource limit = new(TimeSpan.FromSeconds(20));

        while ((await client.GetStatusAsync(limit.Token)).IsBusy)
            await Task.Delay(10, limit.Token);
    }

    private void Write(params string[] clients) => Write(clients, "");

    private void Write(string[] clients, string neighbours) => System.IO.File.WriteAllText(File, Settings(clients, neighbours));

    private static string Settings(string[] clients, string neighbours = "") =>
        $$"""{ "Imagery": { "Clients": [ {{string.Join(", ", clients)}} ], "Neighbours": [ {{neighbours}} ] } }""";

    private static string Client(string name, string key) => $$"""{ "Name": "{{name}}", "KeyHash": "{{HostedServer.HashOf(key)}}" }""";

    /// <summary>The watcher alone over a file, looking every few milliseconds.</summary>
    private sealed class Watched : IAsyncDisposable
    {
        private readonly SettingsWatcher _watcher;

        private readonly TickingTime _time = new();

        private Watched(string file)
        {
            IConfigurationRoot configuration = new ConfigurationBuilder()
                .AddJsonFile(file)
                .AddInMemoryCollection([new(SettingsFile.Variable, file)])
                .Build();
            ServerSettings settings = configuration.GetSection(ServerSettings.SectionName).Get<ServerSettings>()!;

            Live = new LiveSettings(Options.Create(settings));
            _watcher = new SettingsWatcher(configuration, Live, new ServerSettingsValidation(), _time, Log);
        }

        public LiveSettings Live { get; }

        public WrittenLog Log { get; } = new();

        public static async Task<Watched> StartAsync(string file)
        {
            Watched watched = new(file);
            await watched._watcher.StartAsync(CancellationToken.None);

            return watched;
        }

        public Task LookedAsync(int times)
        {
            int until = _time.Ticks + times;

            return Eventually.TrueAsync(() => _time.Ticks >= until);
        }

        public async ValueTask DisposeAsync()
        {
            await _watcher.StopAsync(CancellationToken.None);
            _watcher.Dispose();
        }
    }

    /// <summary>A clock whose timers go off every few milliseconds and are counted.</summary>
    private sealed class TickingTime : TimeProvider
    {
        private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(20);

        private int _ticks;

        public int Ticks => Volatile.Read(ref _ticks);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            base.CreateTimer(Counted(callback), state, Tick, Tick);

        private TimerCallback Counted(TimerCallback callback) => state =>
        {
            callback(state);
            Interlocked.Increment(ref _ticks);
        };
    }

    private sealed class WrittenLog : ILogger<SettingsWatcher>
    {
        public ConcurrentQueue<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Lines.Enqueue(formatter(state, exception));
    }
}
