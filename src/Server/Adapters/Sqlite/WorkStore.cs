using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Configuration;
using Snail.Imagery.Server.Domain.Models;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Adapters.Sqlite;

/// <summary>The queue of work and the installations of models in an SQLite file, so they survive a restart.</summary>
/// <remarks>One connection under one lock: every call touches a handful of rows, and there is one server per file.</remarks>
internal sealed class WorkStore : IWorkStore, IModelUsageStore, IDisposable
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

    /// <summary>Takes over the queue of a server that knew drawings alone.</summary>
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

    private readonly TaskJson _tasks;

    private readonly SqliteConnection _connection;

    private readonly Lock _gate = new();

    /// <summary>Opens the file in the data folder, made when it is not there.</summary>
    public WorkStore(IOptions<ServerSettings> settings, TaskJson tasks)
    {
        _tasks = tasks;
        string folder = ServerSettings.Resolved(settings.Value.DataFolder);

        Directory.CreateDirectory(folder);
        SqliteConnectionStringBuilder address = new() { DataSource = Path.Combine(folder, "drawings.db"), Pooling = false };

        _connection = new SqliteConnection(address.ToString());
        _connection.Open();
        Change(Schema);

        if (Count("SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'drawings'") > 0)
            Change(Succession);
    }

    /// <inheritdoc/>
    public void Add(Work work) => Change(
        """
        INSERT OR IGNORE INTO works (id, client, task, state, urgency, model, asked_at)
        VALUES ($id, $client, $task, $state, $urgency, $model, $asked_at)
        """,
        ("$id", KeyOf(work.Id)),
        ("$client", work.Client),
        ("$task", _tasks.Write(work.Task)),
        ("$state", (int)work.State),
        ("$urgency", (int)work.Task.Urgency),
        ("$model", work.Model),
        ("$asked_at", work.AskedAt.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public Work? Find(Guid id) =>
        Read($"SELECT {Columns} FROM works WHERE id = $id", WorkOf, ("$id", KeyOf(id))).FirstOrDefault();

    /// <inheritdoc/>
    public Work? TakeNext(DateTimeOffset now) =>
        Read(
            $"""
            UPDATE works SET state = {(int)WorkState.Running}, started_at = $now
            WHERE number = (SELECT number FROM works WHERE state = {(int)WorkState.Waiting} ORDER BY urgency DESC, number LIMIT 1)
            RETURNING {Columns}
            """,
            WorkOf,
            ("$now", now.ToUnixTimeMilliseconds())).FirstOrDefault();

    /// <inheritdoc/>
    public void Finish(Guid id, WorkResult result, DateTimeOffset endedAt, DateTimeOffset keptUntil) => Change(
        "UPDATE works SET state = $state, outcome = $outcome, ended_at = $ended_at, kept_until = $kept_until WHERE id = $id",
        ("$id", KeyOf(id)),
        ("$state", (int)(result.Failure is null ? WorkState.Done : WorkState.Failed)),
        ("$outcome", JsonSerializer.Serialize(result, ServerJson.Default.WorkResult)),
        ("$ended_at", endedAt.ToUnixTimeMilliseconds()),
        ("$kept_until", keptUntil.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public void PutBack(Guid id) => Change(
        $"UPDATE works SET state = {(int)WorkState.Waiting}, started_at = NULL WHERE id = $id",
        ("$id", KeyOf(id)));

    /// <inheritdoc/>
    public IReadOnlyList<(Guid Id, int Interruptions)> CountInterrupted() =>
        Read(
            $"UPDATE works SET interruptions = interruptions + 1 WHERE state = {(int)WorkState.Running} RETURNING id, interruptions",
            row => (Guid.Parse(row.GetString(0)), row.GetInt32(1)));

    /// <inheritdoc/>
    public void Remove(Guid id) => Change("DELETE FROM works WHERE id = $id", ("$id", KeyOf(id)));

    /// <inheritdoc/>
    public IReadOnlyList<Guid> Expired(DateTimeOffset now) =>
        Read("SELECT id FROM works WHERE kept_until <= $now", row => Guid.Parse(row.GetString(0)), ("$now", now.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public int CountAhead(Guid id) => Count(
        $"""
        SELECT COUNT(*) FROM works other, works this
        WHERE this.id = $id AND this.state = {(int)WorkState.Waiting} AND other.id <> this.id
          AND (other.state = {(int)WorkState.Running}
            OR (other.state = {(int)WorkState.Waiting}
              AND (other.urgency > this.urgency OR (other.urgency = this.urgency AND other.number < this.number))))
        """,
        ("$id", KeyOf(id)));

    /// <inheritdoc/>
    public int CountUnfinished(string client) =>
        Count($"SELECT COUNT(*) FROM works WHERE client = $client AND state <= {(int)WorkState.Running}", ("$client", client));

    /// <inheritdoc/>
    public int CountUnfinishedWith(string model) =>
        Count($"SELECT COUNT(*) FROM works WHERE model = $model AND state <= {(int)WorkState.Running}", ("$model", model));

    /// <inheritdoc/>
    public int CountIn(WorkState state) => Count("SELECT COUNT(*) FROM works WHERE state = $state", ("$state", (int)state));

    /// <inheritdoc/>
    public void RecordUse(ModelUse use) => Change(
        """
        INSERT INTO model_uses (model, client, last_used_at) VALUES ($model, $client, $at)
        ON CONFLICT (model, client) DO UPDATE SET last_used_at = excluded.last_used_at
        """,
        ("$model", use.Model),
        ("$client", use.Client),
        ("$at", use.LastUsedAt.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public IReadOnlyList<ModelUse> ModelUses() =>
        Read("SELECT model, client, last_used_at FROM model_uses", row => new ModelUse(row.GetString(0), row.GetString(1), DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(2))));

    /// <inheritdoc/>
    public void AddInstallation(Installation installation) => Change(
        "INSERT OR REPLACE INTO installations (model, client, asked_at) VALUES ($model, $client, $at)",
        ("$model", installation.Model),
        ("$client", installation.Client),
        ("$at", installation.AskedAt.ToUnixTimeMilliseconds()));

    /// <inheritdoc/>
    public IReadOnlyList<Installation> Installations() =>
        Read("SELECT model, client, asked_at, failure FROM installations ORDER BY asked_at, model", InstallationOf);

    /// <inheritdoc/>
    public void FailInstallation(string model, ImageryRefusal failure) => Change(
        "UPDATE installations SET failure = $failure WHERE model = $model",
        ("$model", model),
        ("$failure", JsonSerializer.Serialize(failure, ServerJson.Default.ImageryRefusal)));

    /// <inheritdoc/>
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

    private Work WorkOf(SqliteDataReader row) => new()
    {
        Id = Guid.Parse(row.GetString(0)),
        Client = row.GetString(1),
        Task = _tasks.Read(row.GetString(2)),
        State = (WorkState)row.GetInt32(3),
        Model = row.GetString(4),
        AskedAt = DateTimeOffset.FromUnixTimeMilliseconds(row.GetInt64(5)),
        StartedAt = TimeOf(row, 6),
        EndedAt = TimeOf(row, 7),
        KeptUntil = TimeOf(row, 8),
        Result = row.IsDBNull(9) ? null : JsonSerializer.Deserialize(row.GetString(9), ServerJson.Default.WorkResult)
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
