using System.Text.Json.Serialization;
using Snail.MCP.Imagery.Embeddings;
using Snail.Toolkit.Imagery;
using Snail.Toolkit.Imagery.Cutouts;
using Snail.Toolkit.Imagery.Models;

namespace Snail.MCP.Imagery.Tools;

/// <summary>The generated JSON of what the tools take and give: a native build looks nothing up at run time.</summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(Generated))]
[JsonSerializable(typeof(BackgroundRemoval))]
[JsonSerializable(typeof(EnlargedPicture))]
[JsonSerializable(typeof(FoundPictures))]
[JsonSerializable(typeof(SavedVectors))]
[JsonSerializable(typeof(VectorFile))]
[JsonSerializable(typeof(StoppedJob))]
[JsonSerializable(typeof(ModelList))]
[JsonSerializable(typeof(ImageryModel))]
[JsonSerializable(typeof(RemovedModel))]
[JsonSerializable(typeof(Urgency))]
[JsonSerializable(typeof(IReadOnlyList<int>))]
[JsonSerializable(typeof(IReadOnlyList<string>))]
[JsonSerializable(typeof(IReadOnlyList<PictureBox>))]
public sealed partial class ImageryToolJson : JsonSerializerContext;
