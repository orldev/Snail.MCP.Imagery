namespace Snail.Imagery.Server.Domain.Queue;

/// <summary>A piece of work and its place in the queue.</summary>
/// <param name="Work">What waits, with its client and the model it needs.</param>
/// <param name="Ahead">How many come before it.</param>
internal sealed record QueuedWork(Work Work, int Ahead);
