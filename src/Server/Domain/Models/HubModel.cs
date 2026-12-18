namespace Snail.Imagery.Server.Domain.Models;

/// <summary>What Hugging Face says of a model.</summary>
/// <param name="Repository">Its repository, written as its owner does.</param>
/// <param name="Revision">The revision the rest is of.</param>
/// <param name="License">Its license, in the words of Hugging Face; null when its page names none.</param>
/// <param name="IsGated">Whether its files are for signed-in people alone.</param>
/// <param name="BaseModels">The repositories it was made from, as its page names them.</param>
/// <param name="Tags">Its tags, the formats of its weights among them.</param>
/// <param name="Files">Every file of the revision, with its size.</param>
internal sealed record HubModel(
    string Repository,
    string Revision,
    string? License,
    bool IsGated,
    IReadOnlyList<string> BaseModels,
    IReadOnlyList<string> Tags,
    IReadOnlyList<HubFile> Files);
