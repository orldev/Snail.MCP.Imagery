using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Queue;

/// <summary>What asking for work came to: the work, new or already there, or a refusal.</summary>
/// <param name="Queued">The work; null when it was refused.</param>
/// <param name="IsNew">Whether this call made it.</param>
/// <param name="Refusal">Why not; null when it was accepted.</param>
internal sealed record EnqueueResult(QueuedWork? Queued, bool IsNew = false, ImageryRefusal? Refusal = null);
