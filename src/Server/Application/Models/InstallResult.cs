using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Application.Models;

/// <summary>What asking for a model came to: the model, or a refusal.</summary>
/// <param name="Model">The model; null when it was refused.</param>
/// <param name="IsNew">Whether this call began the installation.</param>
/// <param name="Refusal">Why not; null when it was accepted.</param>
internal sealed record InstallResult(ImageryModel? Model, bool IsNew = false, ImageryRefusal? Refusal = null);
