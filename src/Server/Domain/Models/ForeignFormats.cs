namespace Snail.Imagery.Server.Domain.Models;

/// <summary>The formats weights are packed in for other programs, under the tags Hugging Face gives them.</summary>
/// <remarks>Such a model has every folder of its family, so only its tags say before gigabytes of download that mflux cannot read it.</remarks>
internal static class ForeignFormats
{
    private static readonly IReadOnlySet<string> Tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "awq",
        "bitsandbytes",
        "gguf",
        "gptq",
        "nunchaku",
        "onnx",
        "sdnq",
        "torchao"
    };

    /// <summary>The first of such formats among the tags of a model; null when there is none.</summary>
    public static string? Find(IReadOnlyList<string> tags) => tags.FirstOrDefault(Tags.Contains);
}
