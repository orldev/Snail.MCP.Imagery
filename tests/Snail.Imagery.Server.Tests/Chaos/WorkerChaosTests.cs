using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.Imagery.Server.Tests.Chaos;

/// <summary>What one broken work does to the queue everybody stands in.</summary>
public sealed class WorkerChaosTests : IDisposable
{
    private const int MaxStarts = 6;

    private static readonly TimeSpan Enough = TimeSpan.FromSeconds(15);

    private readonly ServerFolder _folder = new();

    public void Dispose()
    {
        foreach (string locked in Directory.EnumerateDirectories(_folder.Data, "locked", SearchOption.AllDirectories))
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        _folder.Dispose();
    }

    /// <summary>
    /// Breaks the queue with a work this server cannot read, such as one a newer server left before it was rolled back:
    /// the queue is read outside the guard that turns a failure into an outcome, so the whole server stops.
    /// </summary>
    [Fact]
    public async Task Line_WithAWorkNobodyCanRead_DrawsTheNextOneWithoutARestart()
    {
        using (HostedServer first = new(_folder, new HeldDrawingEngine()))
            await first.Client().GetStatusAsync();

        InsertUnreadable();

        Assert.Equal(1, await StartsUntilDrawnAsync(() => new HeldDrawingEngine()));
    }

    /// <summary>
    /// Breaks the end of a work with a folder that cannot be deleted: the outcome is written after the deletion, outside
    /// any guard, so the server stops and does the work again when it is back.
    /// </summary>
    [Fact]
    public async Task Line_WhenTheLeftoversOfAWorkCannotBeDeleted_DrawsTheNextOneWithoutARestart()
    {
        using (HostedServer first = new(_folder, new HeldDrawingEngine(isHolding: true)))
            await first.Client().Drawings.StartAsync(Guid.CreateVersion7(), new DrawingRequest { Prompt = "locked" });

        Assert.Equal(1, await StartsUntilDrawnAsync(() => new HeldDrawingEngine { Instead = LockedOrDrawn }));
    }

    private DrawingResult LockedOrDrawn(DrawingInstructions task)
    {
        string folder = Directory.EnumerateDirectories(Path.Combine(_folder.Data, "pictures")).Max(StringComparer.Ordinal)!;

        if (task.Prompt != "locked")
        {
            string drawn = Path.Combine(_folder.Root, $"{Guid.NewGuid():N}.png");
            ServerFolder.WritePicture(drawn, task.Width, task.Height);

            return new DrawingResult([drawn]);
        }

        string locked = Directory.CreateDirectory(Path.Combine(folder, "locked")).FullName;
        File.WriteAllText(Path.Combine(locked, "inner"), "");
        File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserExecute);

        return new DrawingResult([], new ImageryRefusal("broken", null, RefusalTypes.Engine));
    }

    /// <summary>How many times the server is started, as launchd does after each death, until a sound drawing is drawn.</summary>
    private async Task<int> StartsUntilDrawnAsync(Func<HeldDrawingEngine> engine)
    {
        Guid id = Guid.CreateVersion7();

        for (int start = 1; start <= MaxStarts; start++)
        {
            using HostedServer server = new(_folder, engine());

            try
            {
                IImageryClient client = server.Client();
                CancellationToken stopping = server.Part<IHostApplicationLifetime>().ApplicationStopping;
                await client.Drawings.StartAsync(id, new DrawingRequest { Prompt = "sound" });
                using CancellationTokenSource limit = CancellationTokenSource.CreateLinkedTokenSource(stopping);
                limit.CancelAfter(Enough);

                while (!limit.IsCancellationRequested)
                {
                    if (await client.Drawings.FindAsync(id, cancellationToken: limit.Token) is { State: DrawingState.Drawn })
                        return start;

                    await Task.Delay(20, limit.Token);
                }
            }
            catch (Exception failure) when (failure is OperationCanceledException or ObjectDisposedException or InvalidOperationException or HttpRequestException or ImageryException)
            {
                continue;
            }
        }

        return int.MaxValue;
    }

    private void InsertUnreadable()
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder.Data, "drawings.db"), Pooling = false }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText =
            """
            INSERT INTO works (id, client, task, state, urgency, model, asked_at)
            VALUES ('0193b1f0-0000-7000-8000-000000000009', 'folio', '{"$type":"video","request":{}}', 0, 1, 'flux2-klein-4b', 1765850000000)
            """;
        command.ExecuteNonQuery();
    }
}
