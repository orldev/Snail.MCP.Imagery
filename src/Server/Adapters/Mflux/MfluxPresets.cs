namespace Snail.Imagery.Server.Adapters.Mflux;

/// <summary>How mflux draws with a model.</summary>
/// <param name="Program">The program of mflux that draws with it.</param>
/// <param name="Bits">What its weights are quantized to while it draws.</param>
/// <param name="Guidance">How hard it is held to the prompt; the program's own choice when null.</param>
internal sealed record MfluxPresets(string Program, int Bits, int? Guidance = null)
{
    /// <summary>The presets of every model that draws, by its name in the catalog.</summary>
    private static readonly IReadOnlyDictionary<string, MfluxPresets> Known = new Dictionary<string, MfluxPresets>(StringComparer.Ordinal)
    {
        ["flux2-klein-4b"] = new("mflux-generate-flux2", Bits: 8),
        ["z-image-turbo"] = new("mflux-generate-z-image-turbo", Bits: 8),
        ["qwen-image-edit-2511"] = new("mflux-generate-qwen-edit", Bits: 8, Guidance: 1)
    };

    /// <summary>The presets of the model of that name; null when mflux does not draw with it.</summary>
    public static MfluxPresets? Of(string model) => Known.GetValueOrDefault(model);
}
