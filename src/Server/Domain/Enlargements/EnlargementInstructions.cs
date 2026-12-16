using Snail.Imagery.Server.Domain.Models;

namespace Snail.Imagery.Server.Domain.Enlargements;

/// <summary>What an engine is told to make larger, every choice already made.</summary>
/// <param name="Picture">The file of the picture, upright and without transparency.</param>
/// <param name="Model">The model that does it.</param>
/// <param name="ShortSide">The shorter side of the larger picture in pixels; the other follows the shape.</param>
/// <param name="Seed">The seed of what the model makes up.</param>
internal sealed record EnlargementInstructions(string Picture, KnownModel Model, int ShortSide, int Seed);
