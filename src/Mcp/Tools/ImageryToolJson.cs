using System.Text.Json.Serialization;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.Cutouts;
using Snail.MCP.Imagery.Domain.Drawings;
using Snail.MCP.Imagery.Domain.Embeddings;
using Snail.MCP.Imagery.Domain.Enlargements;
using Snail.MCP.Imagery.Domain.Models;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.History;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The generated JSON of what the tools take and give: a native build looks nothing up at run time.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DrawingResult))]
[JsonSerializable(typeof(CutoutResult))]
[JsonSerializable(typeof(EnlargementResult))]
[JsonSerializable(typeof(BatchResult<BatchedPicture>))]
[JsonSerializable(typeof(BatchResult<BatchedDrawing>))]
[JsonSerializable(typeof(SearchResult))]
[JsonSerializable(typeof(EmbeddingResult))]
[JsonSerializable(typeof(StoppedJob))]
[JsonSerializable(typeof(HistoryEntry))]
[JsonSerializable(typeof(WorkKind?))]
[JsonSerializable(typeof(ModelList))]
[JsonSerializable(typeof(ImageryModel))]
[JsonSerializable(typeof(RemovedModel))]
[JsonSerializable(typeof(AddedPurpose?))]
[JsonSerializable(typeof(DateOnly?))]
[JsonSerializable(typeof(Urgency))]
[JsonSerializable(typeof(IReadOnlyList<int>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<PictureBox>))]
[JsonSerializable(typeof(IReadOnlyList<WantedDrawing>))]
public sealed partial class ImageryToolJson : JsonSerializerContext;
