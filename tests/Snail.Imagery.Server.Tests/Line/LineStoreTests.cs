using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Drawings;
using Snail.Imagery.Server.Line;

namespace Snail.Imagery.Server.Tests.Line;

/// <summary>The file of the line across versions of the server.</summary>
public sealed class LineStoreTests : IDisposable
{
    /// <summary>The table as the server wrote it while it knew drawings alone, with one that waits and one that is drawn.</summary>
    private const string Former =
        """
        CREATE TABLE drawings (
            number INTEGER PRIMARY KEY AUTOINCREMENT, id TEXT NOT NULL UNIQUE, client TEXT NOT NULL, request TEXT NOT NULL,
            state INTEGER NOT NULL, urgency INTEGER NOT NULL, model TEXT NOT NULL, steps INTEGER NOT NULL, seeds TEXT NOT NULL,
            asked_at INTEGER NOT NULL, started_at INTEGER, ended_at INTEGER, kept_until INTEGER, interruptions INTEGER NOT NULL DEFAULT 0, outcome TEXT);
        INSERT INTO drawings (id, client, request, state, urgency, model, steps, seeds, asked_at) VALUES
            ('0193b1f0-0000-7000-8000-000000000001', 'folio', '{"prompt":"a lemon","model":null,"width":640,"height":256,"seeds":[7],"steps":null,"urgency":"high"}', 0, 2, 'flux2-klein-4b', 4, '[7]', 1765850000000);
        INSERT INTO drawings (id, client, request, state, urgency, model, steps, seeds, asked_at, outcome) VALUES
            ('0193b1f0-0000-7000-8000-000000000002', 'folio', '{"prompt":"a pear"}', 2, 1, 'flux2-klein-4b', 4, '[9]', 1765850000000,
             '{"pictures":[{"number":1,"seed":9,"width":16,"height":16,"bytes":12}],"failure":null,"revision":"r","engine":"mflux 0.24.0"}');
        """;

    private readonly ServerFolder _folder = new(hasModel: false);

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void Open_TheFileOfAnEarlierServer_TakesItsDrawingsOver()
    {
        Directory.CreateDirectory(_folder.Data);

        using (SqliteConnection former = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder.Data, "drawings.db"), Pooling = false }.ToString()))
        {
            former.Open();
            using SqliteCommand command = former.CreateCommand();
            command.CommandText = Former;
            command.ExecuteNonQuery();
        }

        IOptions<ServerSettings> settings = Options.Create(new ServerSettings { DataFolder = _folder.Data });

        using (LineStore store = new(settings))
            Assert.Equal(1, store.CountIn(WorkState.Waiting));

        using LineStore reopened = new(settings);
        Work drawn = reopened.Find(Guid.Parse("0193b1f0-0000-7000-8000-000000000002"))!;
        Work waiting = reopened.TakeNext(DateTimeOffset.UtcNow)!;
        DrawingTask task = Assert.IsType<DrawingTask>(waiting.Task);

        Assert.Equal(("a lemon", 640, 4, 7), (task.Request.Prompt, task.Request.Width, task.Steps, Assert.Single(task.Seeds)));
        Assert.Empty(task.Photos);
        Assert.Equal(9, Assert.Single(drawn.Outcome!.Pictures).Seed);
    }
}
