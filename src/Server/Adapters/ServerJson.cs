using System.Text.Json.Serialization;
using Snail.Imagery.Server.Domain.Cutouts;
using Snail.Imagery.Server.Domain.Drawings;
using Snail.Imagery.Server.Domain.Embeddings;
using Snail.Imagery.Server.Domain.Enlargements;
using Snail.Imagery.Server.Domain.Queue;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Drawings;
using Snail.Toolkit.Imagery.Embeddings;
using Snail.Toolkit.Imagery.Enlargements;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters;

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
[JsonSerializable(typeof(ModelAddition))]
[JsonSerializable(typeof(IReadOnlyList<UnlistedModel>))]
[JsonSerializable(typeof(ImageryStatus))]
[JsonSerializable(typeof(ImageryRefusal))]
[JsonSerializable(typeof(WorkTask))]
[JsonSerializable(typeof(DrawingTask))]
[JsonSerializable(typeof(CutoutTask))]
[JsonSerializable(typeof(EnlargementTask))]
[JsonSerializable(typeof(WorkResult))]
[JsonSerializable(typeof(CutoutInstructions))]
[JsonSerializable(typeof(IReadOnlyList<Silhouette>))]
[JsonSerializable(typeof(EmbeddingRequest))]
[JsonSerializable(typeof(TextEmbeddingRequest))]
[JsonSerializable(typeof(EmbeddingReport))]
[JsonSerializable(typeof(EmbeddingInstructions))]
[JsonSerializable(typeof(TextEmbeddingInstructions))]
[JsonSerializable(typeof(IReadOnlyList<Embedding>))]
internal sealed partial class ServerJson : JsonSerializerContext;
