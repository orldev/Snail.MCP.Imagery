using Snail.Toolkit.Imagery.Models;

namespace Snail.Imagery.Server.Configuration;

/// <summary>The settings bound from the "Imagery" section: where things lie on this Mac and who may draw.</summary>
internal sealed class ServerSettings
{
    /// <summary>Name of the configuration section the settings are bound from.</summary>
    public const string SectionName = "Imagery";

    /// <summary>The folder of the queue, the pictures sent and those made; a leading ~ is the home folder.</summary>
    public string DataFolder { get; set; } = "~/.snail-imagery";

    /// <summary>The folder of mflux's programs, with hf beside them.</summary>
    public string ProgramsFolder { get; set; } = "~/.local/share/uv/tools/mflux/bin";

    /// <summary>The Hugging Face cache that holds the weights.</summary>
    public string ModelsFolder { get; set; } = "~/.cache/huggingface/hub";

    /// <summary>The model that draws from words alone when a request names none.</summary>
    public string DefaultModel { get; set; } = "flux2-klein-4b";

    /// <summary>The model that draws from photos when a request names none.</summary>
    public string DefaultEditingModel { get; set; } = "qwen-image-edit-2511";

    /// <summary>The model that finds the subject of a picture when a request names none.</summary>
    public string DefaultSubjectModel { get; set; } = "birefnet";

    /// <summary>The model that finds the things in boxes when a request names none.</summary>
    public string DefaultBoxesModel { get; set; } = "sam-vit-b";

    /// <summary>The model that makes pictures larger when a request names none.</summary>
    public string DefaultEnlargingModel { get; set; } = "seedvr2-3b";

    /// <summary>The model that turns pictures into vectors when a request names none.</summary>
    public string DefaultEmbeddingModel { get; set; } = "siglip2-base-224";

    /// <summary>What an installation leaves free on the disk of the weights.</summary>
    public long SpareBytes { get; set; } = 20_000_000_000;

    /// <summary>The programs that run the same weights past the server: without them it would call a model unused that is not.</summary>
    public List<NeighbourSettings> Neighbours { get; set; } = [];

    /// <summary>How long each picture of a drawing from words alone, one cutout or one enlargement may take before its program is stopped.</summary>
    public TimeSpan WorkTimeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>The same for each picture of a drawing from photos.</summary>
    /// <remarks>Both are counted by the picture: one of the largest takes minutes, so eight seeds would never fit into a limit that stops one that hangs.</remarks>
    public TimeSpan EditingTimeout { get; set; } = TimeSpan.FromMinutes(30);

    /// <summary>How long a download of a model may go on without a new byte before it is stopped.</summary>
    public TimeSpan StallTimeout { get; set; } = TimeSpan.FromMinutes(10);

    /// <summary>How long finished work and its files are kept.</summary>
    public TimeSpan KeptFor { get; set; } = TimeSpan.FromDays(1);

    /// <summary>The most unfinished work of one client.</summary>
    public int MostUnfinished { get; set; } = 50;

    /// <summary>The clients that may draw.</summary>
    public List<ClientSettings> Clients { get; set; } = [];

    /// <summary>The model used when a request for <paramref name="purpose"/> names none.</summary>
    public string DefaultFor(ModelPurpose purpose) => purpose switch
    {
        ModelPurpose.Subject => DefaultSubjectModel,
        ModelPurpose.Boxes => DefaultBoxesModel,
        ModelPurpose.Editing => DefaultEditingModel,
        ModelPurpose.Enlarging => DefaultEnlargingModel,
        ModelPurpose.Embedding => DefaultEmbeddingModel,
        _ => DefaultModel
    };

    /// <summary>A path of the settings with its leading ~ replaced by the home folder.</summary>
    public static string Resolved(string path) =>
        path.StartsWith("~/", StringComparison.Ordinal)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path[2..])
            : Path.GetFullPath(path);
}
