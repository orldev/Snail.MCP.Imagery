using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Domain.Models;

/// <summary>The families of models this server can add from Hugging Face.</summary>
/// <remarks>
/// Those mflux 0.24.0 runs from one repository whose license is open and whose files anybody may download. A family mflux learns
/// later is one more entry here and its presets beside the engine.
/// </remarks>
internal static class ModelFamilies
{
    private static readonly IReadOnlyList<string> Diffusers = ["text_encoder/*", "tokenizer/*", "transformer/*", "vae/*"];

    private static readonly IReadOnlyList<ModelPurpose> Drawing = [ModelPurpose.Drawing];

    private static readonly IReadOnlyList<ModelPurpose> Editing = [ModelPurpose.Editing];

    private static readonly IReadOnlyList<ModelPurpose> Both = [ModelPurpose.Drawing, ModelPurpose.Editing];

    /// <summary>All of them.</summary>
    public static IReadOnlyList<ModelFamily> All { get; } =
    [
        Of("flux2-klein-4b", "FLUX.2 klein 4B", "black-forest-labs/FLUX.2-klein-4B", "e7b7dc27f91deacad38e78976d1f2b499d76a294", Both, steps: 4),
        Of("flux2-klein-base-4b", "FLUX.2 klein base 4B", "black-forest-labs/FLUX.2-klein-base-4B", "a3b4f4849157f664bdbc776fd7453c2783562f4d", Both, steps: 50),
        Of("z-image-turbo", "Z-Image Turbo", "Tongyi-MAI/Z-Image-Turbo", "f332072aa78be7aecdf3ee76d5c247082da564a6", Drawing, steps: 9),
        Of("z-image", "Z-Image", "Tongyi-MAI/Z-Image", "04cc4abb7c5069926f75c9bfde9ef43d49423021", Drawing, steps: 50),
        Of("qwen-image", "Qwen-Image 2512", "Qwen/Qwen-Image-2512", "25468b98e3276ca6700de15c6628e51b7de54a26", Drawing, steps: 20),
        Of("qwen-image-edit", "Qwen-Image-Edit 2509", "Qwen/Qwen-Image-Edit-2509", "d3968ef930e841f4c73640fb8afa3b306a78167e", Editing, steps: 20),
        Of("qwen-image-edit-2511", "Qwen-Image-Edit 2511", "Qwen/Qwen-Image-Edit-2511", "6f3ccc0b56e431dc6a0c2b2039706d7d26f22cb9", Editing, steps: 20),
        Of("ernie-image", "ERNIE-Image", "baidu/ERNIE-Image", "5346b31d68c9c23758ba56ef8be5e9dc174c7f99", Drawing, steps: 50),
        Of("ernie-image-turbo", "ERNIE-Image Turbo", "baidu/ERNIE-Image-Turbo", "bc68c81e2a1730a394d5fc9fae70713dee940140", Drawing, steps: 8),
        Of("moss-image-sft", "MOSS-Image SFT", "OpenMOSS-Team/MOSS-Image-SFT", "f972bd4b4b9e3852133cc5da954d87bc32cd8fb9", Drawing, steps: 50),
        Of("moss-image-base", "MOSS-Image Base", "OpenMOSS-Team/MOSS-Image-Base", "85975793d8b3d432f1b6e27f352abaa4c2a4c0d3", Drawing, steps: 50),
        Of("boogu-image-turbo", "Boogu-Image Turbo", "Boogu/Boogu-Image-0.1-Turbo", "53ad54522023f64d049f7f38e4d679359ef3fb92", Drawing, steps: 8) with
        {
            Files = ["mllm/*", "transformer/*", "vae/*"]
        },
        Of("ming-image-design", "Ming-Image Design", "inclusionAI/Ming-Image-0.1-Design", "208087ada1486931692c1896f38d4cd16ff3df82", Drawing, steps: 12) with
        {
            Files = ["connector/*", "mllm/*", "mlp/*", "transformer/*", "vae/*"]
        }
    ];

    /// <summary>Their names in one line, for a refusal.</summary>
    public static string Names => string.Join(", ", All.Select(family => family.Name));

    /// <summary>The family of that name or repository; null when there is none.</summary>
    public static ModelFamily? Find(string name) =>
        All.FirstOrDefault(family => IsSame(family.Name, name) || IsSame(family.Repository, name));

    private static bool IsSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static ModelFamily Of(string name, string title, string repository, string revision, IReadOnlyList<ModelPurpose> purposes, int steps) => new()
    {
        Name = name,
        Title = title,
        Repository = repository,
        Revision = revision,
        Files = Diffusers,
        Purposes = purposes,
        UsualSteps = steps
    };
}
