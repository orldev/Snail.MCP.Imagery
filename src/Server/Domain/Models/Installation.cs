using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>A model somebody asked for.</summary>
/// <param name="Model">The model.</param>
/// <param name="Client">Who asked.</param>
/// <param name="AskedAt">When.</param>
/// <param name="Failure">Why it ended without the weights; null while it waits or goes on.</param>
internal sealed record Installation(string Model, string Client, DateTimeOffset AskedAt, ImageryRefusal? Failure = null);
