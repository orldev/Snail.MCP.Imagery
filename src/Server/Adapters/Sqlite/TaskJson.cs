using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Snail.Imagery.Server.Domain.Queue;

namespace Snail.Imagery.Server.Adapters.Sqlite;

/// <summary>The tasks of the queue as JSON that begins with the word of their kind.</summary>
/// <remarks>So a new kind of work needs no column of its own, and no change here: it brings its <see cref="TaskName"/>.</remarks>
internal sealed class TaskJson(IEnumerable<TaskName> names)
{
    private readonly JsonTypeInfo<WorkTask> _type = TypeOf([.. names]);

    /// <summary>A task in words.</summary>
    public string Write(WorkTask task) => JsonSerializer.Serialize(task, _type);

    /// <summary>The task those words say.</summary>
    public WorkTask Read(string words) => JsonSerializer.Deserialize(words, _type)!;

    private static JsonTypeInfo<WorkTask> TypeOf(IReadOnlyList<TaskName> names)
    {
        JsonSerializerOptions options = new(ServerJson.Default.Options)
        {
            TypeInfoResolver = ServerJson.Default.WithAddedModifier(type => AddNames(type, names))
        };

        return (JsonTypeInfo<WorkTask>)options.GetTypeInfo(typeof(WorkTask));
    }

    private static void AddNames(JsonTypeInfo type, IReadOnlyList<TaskName> names)
    {
        if (type.Type != typeof(WorkTask))
            return;

        JsonPolymorphismOptions kinds = new();

        foreach (TaskName name in names)
            kinds.DerivedTypes.Add(new JsonDerivedType(name.Task, name.Name));

        type.PolymorphismOptions = kinds;
    }
}
