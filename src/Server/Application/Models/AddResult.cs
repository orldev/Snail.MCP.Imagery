using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>What adding a model came to: the model on the list, or a refusal.</summary>
/// <param name="Model">The model; null when it was refused.</param>
/// <param name="IsNew">Whether this call put it there.</param>
/// <param name="Refusal">Why not; null when it is there.</param>
internal sealed record AddResult(KnownModel? Model, bool IsNew = false, ImageryRefusal? Refusal = null);
