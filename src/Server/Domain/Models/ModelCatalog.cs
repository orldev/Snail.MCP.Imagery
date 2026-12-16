using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>The models this server knows how to run, installed or not.</summary>
/// <remarks>Open licenses alone: what the server makes goes into products. That rules out RMBG-2.0.</remarks>
internal static class ModelCatalog
{
    /// <summary>The folders of a repository mflux reads; the rest are pictures and the same weights once more in one file.</summary>
    private static readonly IReadOnlyList<string> Diffusers = ["text_encoder/*", "tokenizer/*", "transformer/*", "vae/*"];

    /// <summary>All of them.</summary>
    public static IReadOnlyList<KnownModel> All { get; } =
    [
        new()
        {
            Name = "flux2-klein-4b",
            Title = "FLUX.2 klein 4B",
            Purpose = ModelPurpose.Drawing,
            License = "Apache-2.0",
            Repository = "black-forest-labs/FLUX.2-klein-4B",
            Revision = "e7b7dc27f91deacad38e78976d1f2b499d76a294",
            Files = Diffusers,
            Bytes = 15_980_130_813,
            Drawing = new DrawingHabits("mflux-generate-flux2", UsualSteps: 4, Bits: 8)
        },
        new()
        {
            Name = "z-image-turbo",
            Title = "Z-Image Turbo",
            Purpose = ModelPurpose.Drawing,
            License = "Apache-2.0",
            Repository = "Tongyi-MAI/Z-Image-Turbo",
            Revision = "f332072aa78be7aecdf3ee76d5c247082da564a6",
            Files = Diffusers,
            Bytes = 32_848_304_893,
            Drawing = new DrawingHabits("mflux-generate-z-image-turbo", UsualSteps: 9, Bits: 8)
        },
        new()
        {
            Name = "qwen-image-edit-2511",
            Title = "Qwen-Image-Edit 2511 Lightning",
            Purpose = ModelPurpose.Editing,
            License = "Apache-2.0",
            Repository = "Qwen/Qwen-Image-Edit-2511",
            Revision = "6f3ccc0b56e431dc6a0c2b2039706d7d26f22cb9",
            Files = Diffusers,
            Adapter = new WeightPart(
                "lightx2v/Qwen-Image-Edit-2511-Lightning",
                "107d238d68b8387e32843d0b4a2e24ceb0d3ad86",
                ["Qwen-Image-Edit-2511-Lightning-8steps-V1.0-bf16.safetensors"]),
            Bytes = 58_554_182_709,
            Drawing = new DrawingHabits("mflux-generate-qwen-edit", UsualSteps: 8, Bits: 8, Guidance: 1),
            IsMemoryFilling = true
        },
        new()
        {
            Name = "birefnet",
            Title = "BiRefNet",
            Purpose = ModelPurpose.Subject,
            License = "MIT",
            Repository = "onnx-community/BiRefNet-ONNX",
            Revision = "534d3c82d3bb8b2f0867db6dfbc3a525b8e42f67",
            Files = ["onnx/model.onnx"],
            Bytes = 972_666_916
        },
        new()
        {
            Name = "birefnet-lite",
            Title = "BiRefNet lite",
            Purpose = ModelPurpose.Subject,
            License = "MIT",
            Repository = "onnx-community/BiRefNet_lite-ONNX",
            Revision = "de15b22ba131738a16dff04aab8bdf8dc32e3ac1",
            Files = ["onnx/model.onnx"],
            Bytes = 224_005_088
        },
        new()
        {
            Name = "sam-vit-b",
            Title = "Segment Anything ViT-B",
            Purpose = ModelPurpose.Boxes,
            License = "Apache-2.0",
            Repository = "metercai/rembg",
            Revision = "b92183597342f7380fbf534b41967695f3febb74",
            Files = ["inpaint/sam_vit_b_01ec64.encoder.onnx", "inpaint/sam_vit_b_01ec64.decoder.onnx"],
            Bytes = 375_717_880
        },
        new()
        {
            Name = "seedvr2-3b",
            Title = "SeedVR2 3B",
            Purpose = ModelPurpose.Enlarging,
            License = "Apache-2.0",
            Repository = "numz/SeedVR2_comfyUI",
            Revision = "09ced71023636e9bc8cdf9cdecfb2625d1e691e8",
            Files = ["seedvr2_ema_3b_fp16.safetensors", "ema_vae_fp16.safetensors"],
            Bytes = 7_284_343_622
        },
        new()
        {
            Name = "siglip2-base-224",
            Title = "SigLIP 2 base 224",
            Purpose = ModelPurpose.Embedding,
            License = "Apache-2.0",
            Repository = "onnx-community/siglip2-base-patch16-224-ONNX",
            Revision = "dedd1e35000301332db9d8d769b3c0f9d5af72ad",
            Files = ["onnx/vision_model.onnx", "onnx/text_model_fp16.onnx", "tokenizer.model"],
            Bytes = 940_910_985,
            Dimensions = 768
        }
    ];

    /// <summary>Their names in one line, for a refusal.</summary>
    public static string Names => string.Join(", ", All.Select(model => model.Name));

    /// <summary>The names of those for <paramref name="purpose"/> in one line, for a refusal.</summary>
    public static string NamesFor(ModelPurpose purpose) => string.Join(", ", All.Where(model => model.Purpose == purpose).Select(model => model.Name));

    /// <summary>The model of that name; null when there is none.</summary>
    public static KnownModel? Find(string name) => All.FirstOrDefault(model => string.Equals(model.Name, name, StringComparison.Ordinal));

    /// <summary>The model of that name for <paramref name="purpose"/>; null when there is none.</summary>
    public static KnownModel? Find(string name, ModelPurpose purpose) => Find(name) is { } model && model.Purpose == purpose ? model : null;
}
