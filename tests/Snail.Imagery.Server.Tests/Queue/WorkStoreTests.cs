using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Adapters.Sqlite;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Pictures;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;

namespace Snail.Imagery.Server.Tests.Queue;

/// <summary>The file of the queue across versions of the server.</summary>
public sealed class WorkStoreTests : IDisposable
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

        WriteFormer();

        using (Database opened = Opened())
            Assert.Equal(1, StoreIn(opened).CountIn(WorkState.Waiting));

        using Database database = Opened();
        WorkStore reopened = StoreIn(database);
        Work drawn = reopened.Find(Guid.Parse("0193b1f0-0000-7000-8000-000000000002"))!;
        Work waiting = reopened.TakeNext(DateTimeOffset.UtcNow)!;
        DrawingTask task = Assert.IsType<DrawingTask>(waiting.Task);

        Assert.Equal(("a lemon", 640, 4, 7), (task.Request.Prompt, task.Request.Width, task.Steps, Assert.Single(task.Seeds)));
        Assert.Empty(task.Photos);
        Assert.Equal(9, Assert.Single(drawn.Result!.Pictures).Seed);
    }

    /// <summary>A server of drawings alone started between two of these writes its table anew, with the ids this one took over before.</summary>
    [Fact]
    public void Open_TheFileOfAnEarlierServerAgain_TakesOverWhatIsNew()
    {
        Directory.CreateDirectory(_folder.Data);
        WriteFormer();

        using (Database first = Opened())
            _ = StoreIn(first);

        WriteFormer();
        using Database database = Opened();

        Assert.Equal(1, StoreIn(database).CountIn(WorkState.Waiting));
    }

    /// <summary>A server that comes after this one finds work that waits in these words, and the one before it wrote the same.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public void Add_WorkOfEachKind_KeepsItInTheWordsOfEarlierServers(object task, string kept)
    {
        Work asked = new() { Id = Guid.CreateVersion7(), Client = "folio", Task = (WorkTask)task, State = WorkState.Waiting, Model = "m", AskedAt = DateTimeOffset.UtcNow };

        using Database database = Opened();
        WorkStore store = StoreIn(database);
        store.Add(asked);
        Work found = store.Find(asked.Id)!;

        Assert.Equal(kept, KeptTask());
        Assert.True(found.Task.IsAskedLike(asked.Task));
    }

    public static TheoryData<object, string> Kinds { get; } = new()
    {
        {
            new DrawingTask(new DrawingRequest { Prompt = "a lemon", Width = 640, Seeds = [7] }, 4, [7]) { Photos = [new SourcePicture(16, 8, "ab")] },
            """{"$type":"drawing","request":{"prompt":"a lemon","model":null,"width":640,"height":null,"seeds":[7],"steps":null,"urgency":"normal"},"steps":4,"seeds":[7],"photos":[{"width":16,"height":8,"hash":"ab"}],"urgency":"normal"}"""
        },
        {
            new CutoutTask(new CutoutRequest { Boxes = [new Box(0.1, 0.2, 0.5, 0.6)], Urgency = Urgency.High }, new SourcePicture(16, 8, "ab")),
            """{"$type":"cutout","request":{"boxes":[{"left":0.1,"top":0.2,"right":0.5,"bottom":0.6}],"model":null,"urgency":"high"},"source":{"width":16,"height":8,"hash":"ab"},"urgency":"high"}"""
        },
        {
            new EnlargementTask(new EnlargementRequest { Scale = 3 }, new SourcePicture(16, 8, "ab")),
            """{"$type":"enlargement","request":{"scale":3,"model":null,"urgency":"normal"},"source":{"width":16,"height":8,"hash":"ab"},"urgency":"normal"}"""
        }
    };

    private void WriteFormer()
    {
        using SqliteConnection former = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder.Data, "drawings.db"), Pooling = false }.ToString());
        former.Open();
        using SqliteCommand command = former.CreateCommand();
        command.CommandText = Former;
        command.ExecuteNonQuery();
    }

    private Database Opened() => new(Options.Create(new ServerSettings { DataFolder = _folder.Data }));

    private static WorkStore StoreIn(Database database)
    {
        TaskJson tasks = new([new TaskName("drawing", typeof(DrawingTask)), new TaskName("cutout", typeof(CutoutTask)), new TaskName("enlargement", typeof(EnlargementTask))]);

        return new WorkStore(database, tasks);
    }

    private string KeptTask()
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = Path.Combine(_folder.Data, "drawings.db"), Pooling = false }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
        command.CommandText = "SELECT task FROM works";

        return (string)command.ExecuteScalar()!;
    }
}
