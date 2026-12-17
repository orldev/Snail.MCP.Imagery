using Microsoft.Data.Sqlite;
using Snail.Imagery.Server.Application.Ports;
using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Sqlite;

/// <summary>The added models in the SQLite file.</summary>
internal sealed class AddedModelStore : IAddedModelStore
{
    private const string Schema =
        """
        CREATE TABLE IF NOT EXISTS added_models (
            number     INTEGER PRIMARY KEY AUTOINCREMENT,
            name       TEXT    NOT NULL UNIQUE,
            family     TEXT    NOT NULL,
            repository TEXT    NOT NULL UNIQUE,
            revision   TEXT    NOT NULL,
            license    TEXT    NOT NULL,
            purpose    INTEGER NOT NULL,
            bytes      INTEGER NOT NULL
        );
        """;

    private readonly Database _database;

    /// <summary>Opens the table, made when it is not there.</summary>
    public AddedModelStore(Database database)
    {
        _database = database;
        _database.Change(Schema);
    }

    /// <inheritdoc/>
    public IReadOnlyList<AddedModel> All() =>
        _database.Read("SELECT name, family, repository, revision, license, purpose, bytes FROM added_models ORDER BY number", ModelOf);

    /// <inheritdoc/>
    public void Add(AddedModel model) => _database.Change(
        """
        INSERT INTO added_models (name, family, repository, revision, license, purpose, bytes)
        VALUES ($name, $family, $repository, $revision, $license, $purpose, $bytes)
        """,
        ("$name", model.Name),
        ("$family", model.Family),
        ("$repository", model.Repository),
        ("$revision", model.Revision),
        ("$license", model.License),
        ("$purpose", (int)model.Purpose),
        ("$bytes", model.Bytes));

    /// <inheritdoc/>
    public void Remove(string name) => _database.Change("DELETE FROM added_models WHERE name = $name", ("$name", name));

    private static AddedModel ModelOf(SqliteDataReader row) =>
        new(row.GetString(0), row.GetString(1), row.GetString(2), row.GetString(3), row.GetString(4), (ModelPurpose)row.GetInt32(5), row.GetInt64(6));
}
