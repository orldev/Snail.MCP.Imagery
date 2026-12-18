using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A model somebody asked for.</summary>
/// <param name="Model">The name of the model whose weights are wanted.</param>
/// <param name="Client">The name the settings give the client that asked.</param>
/// <param name="AskedAt">When it was asked for, which puts it in line behind the others.</param>
/// <param name="Failure">Why it ended without the weights; null while it waits or goes on.</param>
internal sealed record Installation(string Model, string Client, DateTimeOffset AskedAt, ImageryError? Failure = null);
