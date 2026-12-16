using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Cutouts;

/// <summary>What an engine is told to cut out.</summary>
/// <param name="Source">The file of the picture.</param>
/// <param name="Purpose">What the model is for: the subject, or boxes.</param>
/// <param name="Networks">The files of the model, in the order of the catalog.</param>
/// <param name="Boxes">The boxes; empty for the subject.</param>
internal sealed record CutoutInstructions(string Source, ModelPurpose Purpose, IReadOnlyList<string> Networks, IReadOnlyList<PictureBox> Boxes);
