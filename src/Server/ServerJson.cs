using System.Text.Json.Serialization;
using Snail.Imagery.Server.Engines;
using Snail.Imagery.Server.Line;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server;

/// <summary>The generated JSON of the server: what it answers, what it accepts and what it keeps.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(DrawingRequest))]
[JsonSerializable(typeof(DrawingReport))]
[JsonSerializable(typeof(CutoutRequest))]
[JsonSerializable(typeof(CutoutReport))]
[JsonSerializable(typeof(EnlargementRequest))]
[JsonSerializable(typeof(EnlargementReport))]
[JsonSerializable(typeof(IReadOnlyList<ImageryModel>))]
[JsonSerializable(typeof(ImageryModel))]
[JsonSerializable(typeof(ImageryStatus))]
[JsonSerializable(typeof(ImageryRefusal))]
[JsonSerializable(typeof(WorkTask))]
[JsonSerializable(typeof(WorkOutcome))]
[JsonSerializable(typeof(CutTask))]
[JsonSerializable(typeof(IReadOnlyList<Silhouette>))]
internal sealed partial class ServerJson : JsonSerializerContext;
