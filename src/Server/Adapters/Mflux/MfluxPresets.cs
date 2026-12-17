using Snail.Imagery.Server.Domain.Models;
using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Adapters.Mflux;

/// <summary>How mflux draws with a model.</summary>
/// <param name="Program">The program of mflux that draws with it.</param>
/// <param name="Bits">What its weights are quantized to while it draws.</param>
/// <param name="Guidance">How hard it is held to the prompt; the program's own choice when null.</param>
internal sealed record MfluxPresets(string Program, int Bits = 8, int? Guidance = null)
{
    private static readonly MfluxPresets Moss = new("mflux-generate-moss-image");

    private static readonly MfluxPresets QwenEdit = new("mflux-generate-qwen-edit");

    /// <summary>The presets of every family that draws from words, by its name.</summary>
    private static readonly IReadOnlyDictionary<string, MfluxPresets> Drawing = new Dictionary<string, MfluxPresets>(StringComparer.Ordinal)
    {
        ["flux2-klein-4b"] = new("mflux-generate-flux2"),
        ["flux2-klein-base-4b"] = new("mflux-generate-flux2", Guidance: 4),
        ["z-image-turbo"] = new("mflux-generate-z-image-turbo"),
        ["z-image"] = new("mflux-generate-z-image", Guidance: 4),
        ["qwen-image"] = new("mflux-generate-qwen"),
        ["ernie-image"] = new("mflux-generate-ernie-image"),
        ["ernie-image-turbo"] = new("mflux-generate-ernie-image-turbo"),
        ["moss-image-sft"] = Moss,
        ["moss-image-base"] = Moss,
        ["boogu-image-turbo"] = new("mflux-generate-boogu"),
        ["ming-image-design"] = new("mflux-generate-ming")
    };

    /// <summary>The presets of every family that draws from photos, by its name.</summary>
    private static readonly IReadOnlyDictionary<string, MfluxPresets> Editing = new Dictionary<string, MfluxPresets>(StringComparer.Ordinal)
    {
        ["flux2-klein-4b"] = new("mflux-generate-flux2-edit"),
        ["flux2-klein-base-4b"] = new("mflux-generate-flux2-edit", Guidance: 4),
        ["qwen-image-edit"] = QwenEdit,
        ["qwen-image-edit-2511"] = QwenEdit
    };

    /// <summary>The presets of <paramref name="model"/>; null when mflux does not draw with it.</summary>
    /// <remarks>An adapter teaches a model to draw without being held to the prompt, so one that has it is held by 1.</remarks>
    public static MfluxPresets? Of(KnownModel model)
    {
        IReadOnlyDictionary<string, MfluxPresets> known = model.Purpose == ModelPurpose.Editing ? Editing : Drawing;

        return known.GetValueOrDefault(model.Family ?? model.Name) is { } presets
            ? presets with { Guidance = model.Adapter is null ? presets.Guidance : 1 }
            : null;
    }
}
