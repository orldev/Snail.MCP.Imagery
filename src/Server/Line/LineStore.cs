using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Line;

/// <summary>The line of work and the installations of models in an SQLite file, so they survive a restart.</summary>
/// <remarks>One connection under one lock: every call touches a handful of rows, and there is one server per file.</remarks>
internal sealed class LineStore : IDisposable
{
    private const string Schema =
        """
        PRAGMA journal_mode = WAL;
        PRAGMA synchronous = NORMAL;
        CREATE TABLE IF NOT EXISTS works (
            number        INTEGER PRIMARY KEY AUTOINCREMENT,
            id            TEXT    NOT NULL UNIQUE,
            client        TEXT    NOT NULL,
            task          TEXT    NOT NULL,
            state         INTEGER NOT NULL,
            urgency       INTEGER NOT NULL,
            model         TEXT    NOT NULL,
            asked_at      INTEGER NOT NULL,
            started_at    INTEGER,
            ended_at      INTEGER,
            kept_until    INTEGER,
            interruptions INTEGER NOT NULL DEFAULT 0,
            outcome       TEXT
        );
        CREATE INDEX IF NOT EXISTS line_of_works ON works (state, urgency DESC, number);
        CREATE TABLE IF NOT EXISTS model_uses (
            model        TEXT    NOT NULL,
            client       TEXT    NOT NULL,
            last_used_at INTEGER NOT NULL,
            PRIMARY KEY (model, client)
        );
        CREATE TABLE IF NOT EXISTS installations (
            model    TEXT    NOT NULL PRIMARY KEY,
            client   TEXT    NOT NULL,
            asked_at INTEGER NOT NULL,
            failure  TEXT
        );
        """;

    /// <summary>Takes over the line of a server that knew drawings alone.</summary>
    private const string Succession =
        """
        BEGIN;
        INSERT INTO works (number, id, client, task, state, urgency, model, asked_at, started_at, ended_at, kept_until, interruptions, outcome)
        SELECT number, id, client, json_object('$type', 'drawing', 'request', json(request), 'steps', steps, 'seeds', json(seeds)),
               state, urgency, model, asked_at, started_at, ended_at, kept_until, interruptions, outcome
        FROM drawings;
        DROP TABLE drawings;
        COMMIT;
        """;

    private const string Columns = "id, client, task, state, model, asked_at, started_at, ended_at, kept_until, outcome";

    private readonly SqliteConnection _connection;

    private readonly Lock _gate = new();

    /// <summary>Opens the file in the data folder, made when it is not there.</summary>
    public LineStore(IOptions<ServerSettings> settings)
    {
        string folder = ServerSettings.Resolved(settings.Value.DataFolder);

        Directory.CreateDirectory(folder);
        SqliteConnectionStringBuilder address = new() { DataSource = Path.Combine(folder, "drawings.db"), Pooling = false };

        _connection = new SqliteConnection(address.ToString());
        _connection.Open();
        Change(Schema);

        if (Count("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'drawings'") > 0)
            Change(Succession);
    }

    /// <summary>Puts work at the end of the line; nothing happens when its id is taken.</summary>
    public void Add(Work work) => Change(
        """
        INSERT OR IGNORE INTO works (id, client, task, state, urgency, model, asked_at)
        VALUES ($id, $client, $task, $state, $urgency, $model, $asked_at)
        """,
        ("$id", KeyOf(work.Id)),
        ("$client", work.Client),
        ("$task", JsonSerializer.Serialize(work.Task, ServerJson.Default.WorkTask)),
        ("$state", (int)work.State),
        ("$urgency", (int)work.Task.Urgency),
        ("$model", work.Model),
        ("$asked_at", work.AskedAt.ToUnixTimeMilliseconds()));

    /// <summary>The work of that id, whoever's it is; null when there is none.</summary>
    public Work? Find(Guid id) =>
        Read($"SELECT {Columns} FROM works WHERE id = $id", WorkOf, ("$id", KeyOf(id))).FirstOrDefault();

    /// <summary>Takes the first work of the line and marks it as begun; null when nobody waits.</summary>
    public Work? TakeNext(DateTimeOffset now) =>
        Read(
            $"""
            UPDATE works SET state = {(int)WorkState.Running}, started_at = $now
            WHERE number = (SELECT number FROM works WHERE state = {(int)WorkState.Waiting} ORDER BY urgency DESC, number LIMIT 1)
            RETURNING {Columns}
            """,
            WorkOf,
            ("$now", now.ToUnixTimeMilliseconds())).FirstOrDefault();

    /// <summary>Writes down how work ended; nothing happens when it was removed meanwhile.</summary>
    public void Finish(Guid id, WorkOutcome outcome, DateTimeOffset endedAt, DateTimeOffset keptUntil) => Change(
        "UPDATE works SET state = $state, outcome = $outcome, ended_at = $ended_at, kept_until = $kept_until WHERE id = $id",
        ("$id", KeyOf(id)),
        ("$state", (int)(outcome.Failure is null ? WorkState.Done : WorkState.Failed)),
        ("$outcome", JsonSerializer.Serialize(outcome, ServerJson.Default.WorkOutcome)),
        ("$ended_at", endedAt.ToUnixTimeMilliseconds()),
        ("$kept_until", keptUntil.ToUnixTimeMilliseconds()));

    /// <summary>Puts work stopped in the middle back where it stood in the line.</summary>
    public void PutBack(Guid id) => Change(
        $"UPDATE works SET state = {(int)WorkState.Waiting}, started_at = NULL WHERE id = $id",
        ("$id", KeyOf(id)));

    /// <summary>Counts an interruption for all work a dead server left in the middle, and answers with it and the counts.</summary>
    public IReadOnlyList<(Guid Id, int Interruptions)> CountInterrupted() =>
        Read(
            $"UPDATE works SET interruptions = interruptions + 1 WHERE state = {(int)WorkState.Running} RETURNING id, interruptions",
            row => (Guid.Parse(row.GetString(0)), row.GetInt32(1)));

    /// <summary>Forgets work.</summary>
    public void Remove(Guid id) => Change("DELETE FROM works WHERE id = $id", ("$id", KeyOf(id)));

    /// <summary>The work whose keeping time is over.</summary>
    public IReadOnlyList<Guid> Expired(DateTimeOffset now) =>
        Read("SELECT id FROM works WHERE kept_until <= $now", row => Guid.Parse(row.GetString(0)), ("$now", now.ToUnixTimeMilliseconds()));

    /// <summary>How many pieces of work come before this one: the one being done and those that wait ahead of it.</summary>
    public int CountAhead(Guid id) => Count(
        $"""
        SELECT COUNT(*) FROM works other, works this
        WHERE this.id = $id AND this.state = {(int)WorkState.Waiting} AND other.id <> this.id
          AND (other.state = {(int)WorkState.Running}
            OR (other.state = {(int)WorkState.Waiting}
              AND (other.urgency > this.urgency OR (other.urgency = this.urgency AND other.number < this.number))))
        """,
        ("$id", KeyOf(id)));

    /// <summary>How many pieces of work of a client are not finished.</summary>
    public int CountUnfinished(string client) =>
        Count($"SELECT COUNT(*) FROM works WHERE client = $client AND state <= {(int)WorkState.Running}", ("$client", client));

    /// <summary>How many pieces of work of all clients are not finished and need a model.</summary>
    public int CountUnfinishedWith(string model) =>
        Count($"SELECT COUNT(*) FROM works WHERE model = $model AND state <= {(int)WorkState.Running}", ("$model", model));

    /// <summary>How many pieces of work of all clients stand in <paramref name="state"/>.</summary>
    public int CountIn(WorkState state) => Count("SELECT COUNT(*) FROM works WHERE state = $state", ("$state", (int)state));

    /// <summary>Writes down that a model worked for a client.</summary>
    public void RecordUse(ModelUse use) => Change(
        """
        INSERT INTO model_uses (model, client, last_used_at) VALUES ($model, $client, $at)
        ON CONFLICT (model, client) DO UPDATE SET last_used_at = excluded.last_used_at
        """,
        ("$model", use.Model),
        ("$client", use.Client),
        ("$at", use.LastUsedAt.ToUnixTimeMilliseconds()));

    /// <summary>Who used which model, and when last; kept after the work is forgotten.</summary>
    public IReadOnlyList<ModelUse> ModelUses() =>
        Read("SELECT model, client, last_used_at FROM model_uses", row => new ModelUse(row.GetString(0), row.GetString(1), DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(2))));

    /// <summary>Writes down that a model is asked for, in place of an earlier attempt.</summary>
    public void AddInstallation(Installation installation) => Change(
        "INSERT OR REPLACE INTO installations (model, client, asked_at) VALUES ($model, $client, $at)",
        ("$model", installation.Model),
        ("$client", installation.Client),
        ("$at", installation.AskedAt.ToUnixTimeMilliseconds()));

    /// <summary>The installations under way and those that failed, the oldest first.</summary>
    public IReadOnlyList<Installation> Installations() =>
        Read("SELECT model, client, asked_at, failure FROM installations ORDER BY asked_at, model", InstallationOf);

    /// <summary>Writes down why an installation ended without the weights.</summary>
    public void FailInstallation(string model, ImageryRefusal failure) => Change(
        "UPDATE installations SET failure = $failure WHERE model = $model",
        ("$model", model),
        ("$failure", JsonSerializer.Serialize(failure, ServerJson.Default.ImageryRefusal)));

    /// <summary>Forgets an installation: it is over, or nobody wants it.</summary>
    public void RemoveInstallation(string model) => Change("DELETE FROM installations WHERE model = $model", ("$model", model));

    /// <inheritdoc/>
    public void Dispose() => _connection.Dispose();

    private void Change(string sql, params ReadOnlySpan<(string Name, object Value)> values)
    {
        lock (_gate)
        {
            using SqliteCommand command = CommandOf(sql, values);
            command.ExecuteNonQuery();
        }
    }

    private int Count(string sql, params ReadOnlySpan<(string Name, object Value)> values)
    {
        lock (_gate)
        {
            using SqliteCommand command = CommandOf(sql, values);

            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    private List<T> Read<T>(string sql, Func<SqliteDataReader, T> shape, params ReadOnlySpan<(string Name, object Value)> values)
    {
        lock (_gate)
        {
            using SqliteCommand command = CommandOf(sql, values);
            using SqliteDataReader reader = command.ExecuteReader();
            List<T> rows = [];

            while (reader.Read())
                rows.Add(shape(reader));

            return rows;
        }
    }

    private SqliteCommand CommandOf(string sql, ReadOnlySpan<(string Name, object Value)> values)
    {
        SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;

        foreach ((string name, object value) in values)
            command.Parameters.AddWithValue(name, value);

        return command;
    }

    private static Work WorkOf(SqliteDataReader row) => new()
    {
        Id = Guid.Parse(row.GetString(0)),
        Client = row.GetString(1),
        Task = JsonSerializer.Deserialize(row.GetString(2), ServerJson.Default.WorkTask)!,
        State = (WorkState)row.GetInt32(3),
        Model = row.GetString(4),
        AskedAt = DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(5)),
        StartedAt = TimeOf(row, 6),
        EndedAt = TimeOf(row, 7),
        KeptUntil = TimeOf(row, 8),
        Outcome = row.IsDBNull(9) ? null : JsonSerializer.Deserialize(row.GetString(9), ServerJson.Default.WorkOutcome)
    };

    private static Installation InstallationOf(SqliteDataReader row) => new(
        row.GetString(0),
        row.GetString(1),
        DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(2)),
        row.IsDBNull(3) ? null : JsonSerializer.Deserialize(row.GetString(3), ServerJson.Default.ImageryRefusal));

    private static DateTimeOffset? TimeOf(SqliteDataReader row, int column) =>
        row.IsDBNull(column) ? null : DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(column));

    private static string KeyOf(Guid id) => id.ToString("D");
}
