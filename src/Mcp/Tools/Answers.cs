using System.Text.Json.Serialization;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>A picture saved on this machine.</summary>
/// <param name="File">Its absolute path.</param>
/// <param name="Seed">The seed it was drawn from.</param>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
public sealed record SavedPicture(string File, int Seed, int Width, int Height);

/// <summary>What a generation ends with.</summary>
/// <param name="Pictures">The pictures.</param>
/// <param name="Model">The model that drew them.</param>
/// <param name="Steps">Its steps.</param>
/// <param name="Engine">The program that drew them and its version.</param>
/// <param name="Seconds">How long the drawing took, without the waiting.</param>
public sealed record Generated(IReadOnlyList<SavedPicture> Pictures, string Model, int Steps, string? Engine, double Seconds);

/// <summary>A thing cut out of a picture and saved on this machine.</summary>
/// <param name="File">The absolute path of the thing on transparency.</param>
/// <param name="Mask">The absolute path of its mask; null when none was asked for.</param>
/// <param name="Box">The number of its box, from 1; null for the subject of the picture.</param>
/// <param name="Coverage">The share of its box it fills, or of the whole picture when there was no box.</param>
/// <param name="Sureness">How sure the model is of the outline, from 0 to 1; null when the model does not say.</param>
public sealed record SavedCutout(string File, string? Mask, int? Box, double Coverage, double? Sureness);

/// <summary>What removing a background ends with.</summary>
/// <param name="Cutouts">What was cut out, in the order of the boxes.</param>
/// <param name="EmptyBoxes">The numbers of the boxes nothing was found in.</param>
/// <param name="Width">Width of every file in pixels, the same as the picture's.</param>
/// <param name="Height">Height of every file in pixels, the same as the picture's.</param>
/// <param name="Model">The model that found the outlines.</param>
/// <param name="Engine">The program that ran it and its version.</param>
/// <param name="Seconds">How long the cutting took, without the waiting.</param>
public sealed record BackgroundRemoval(
    IReadOnlyList<SavedCutout> Cutouts,
    IReadOnlyList<int> EmptyBoxes,
    int Width,
    int Height,
    string Model,
    string? Engine,
    double Seconds);

/// <summary>The models of the server.</summary>
/// <param name="Models">All of them, installed or not.</param>
public sealed record ModelList(IReadOnlyList<ImageryModel> Models);

/// <summary>What a removal ends with.</summary>
/// <param name="Name">The model the server no longer has.</param>
public sealed record RemovedModel(string Name);

/// <summary>The generated JSON of what the tools take and give: a native build looks nothing up at run time.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Generated))]
[JsonSerializable(typeof(BackgroundRemoval))]
[JsonSerializable(typeof(ModelList))]
[JsonSerializable(typeof(ImageryModel))]
[JsonSerializable(typeof(RemovedModel))]
[JsonSerializable(typeof(Urgency))]
[JsonSerializable(typeof(IReadOnlyList<int>))]
[JsonSerializable(typeof(IReadOnlyList<PictureBox>))]
public sealed partial class ImageryToolJson : JsonSerializerContext;
