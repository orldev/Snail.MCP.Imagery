namespace Snail.Imagery.Server.Domain.Line;

/// <summary>A piece of work and its place in the line.</summary>
/// <param name="Work">The work.</param>
/// <param name="Ahead">How many come before it.</param>
internal sealed record PlacedWork(Work Work, int Ahead);
