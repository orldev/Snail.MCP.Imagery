namespace Snail.MCP.Imagery.Domain;

/// <summary>What stopping a job ends with.</summary>
/// <param name="Job">The job's resource.</param>
/// <param name="State">Where it stands: cancelled, or how it ended before it could be stopped.</param>
public sealed record StoppedJob(string Job, string State);
