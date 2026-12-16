namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>The word the tasks of one kind are kept under.</summary>
/// <param name="Name">The word; it stays as it is for good, for the queue of a running server holds it.</param>
/// <param name="Task">The type of the tasks.</param>
internal sealed record TaskName(string Name, Type Task);
