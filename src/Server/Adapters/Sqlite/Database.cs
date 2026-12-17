using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Snail.Imagery.Server.Configuration;

namespace Snail.Imagery.Server.Adapters.Sqlite;

/// <summary>The SQLite file in the data folder, so what the server knows survives a restart.</summary>
/// <remarks>One connection under one lock: every call touches a handful of rows, and there is one server per file.</remarks>
internal sealed class Database : IDisposable
{
    private const string Modes =
        """
        PRAGMA journal_mode = WAL;
        PRAGMA synchronous = NORMAL;
        """;

    private readonly SqliteConnection _connection;

    private readonly Lock _gate = new();

    /// <summary>Opens the file, made when it is not there.</summary>
    public Database(IOptions<ServerSettings> settings)
    {
        string folder = ServerSettings.Resolved(settings.Value.DataFolder);

        Directory.CreateDirectory(folder);
        SqliteConnectionStringBuilder address = new() { DataSource = Path.Combine(folder, "drawings.db"), Pooling = false };

        _connection = new SqliteConnection(address.ToString());
        _connection.Open();
        Change(Modes);
    }

    /// <summary>Runs statements that answer with nothing.</summary>
    public void Change(string sql, params ReadOnlySpan<(string Name, object Value)> values)
    {
        lock (_gate)
        {
            using SqliteCommand command = CommandOf(sql, values);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>Runs statements that answer with nothing, all of them or none.</summary>
    /// <remarks>A statement that failed between BEGIN and COMMIT of the text itself left the one connection inside the transaction.</remarks>
    public void ChangeTogether(string sql)
    {
        lock (_gate)
        {
            using SqliteTransaction transaction = _connection.BeginTransaction();
            using SqliteCommand command = CommandOf(sql, []);

            command.Transaction = transaction;
            command.ExecuteNonQuery();
            transaction.Commit();
        }
    }

    /// <summary>The number a query answers with.</summary>
    public int Count(string sql, params ReadOnlySpan<(string Name, object Value)> values)
    {
        lock (_gate)
        {
            using SqliteCommand command = CommandOf(sql, values);

            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>The rows a query answers with, each as <paramref name="shape"/> reads it.</summary>
    public IReadOnlyList<T> Read<T>(string sql, Func<SqliteDataReader, T> shape, params ReadOnlySpan<(string Name, object Value)> values)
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

    /// <inheritdoc/>
    public void Dispose() => _connection.Dispose();

    private SqliteCommand CommandOf(string sql, ReadOnlySpan<(string Name, object Value)> values)
    {
        SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;

        foreach ((string name, object value) in values)
            command.Parameters.AddWithValue(name, value);

        return command;
    }
}
