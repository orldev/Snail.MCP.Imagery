using Snail.MCP.Imagery.Application.Drawings;
using Snail.MCP.Imagery.Application.Ports;
using Snail.MCP.Imagery.Domain;
using Snail.MCP.Imagery.Domain.Batches;
using Snail.MCP.Imagery.Domain.Drawings;
using Snail.MCP.Imagery.Domain.History;
using Snail.Toolkit.Imagery.Drawings;

namespace Snail.MCP.Imagery.Application.Batches;

/// <summary>What earlier calls have drawn already, so that a stopped batch goes on from where it was.</summary>
/// <param name="files">The files of this machine.</param>
/// <param name="works">The drawings of the history.</param>
/// <param name="wanted">The files the drawings of this batch are to be saved as.</param>
internal sealed class EarlierDrawings(ILocalFiles files, IEnumerable<PastWork> works, IEnumerable<string> wanted)
{
    private readonly HashSet<string> _wanted = new(wanted, StringComparer.OrdinalIgnoreCase);

    private readonly ILookup<string, PastWork> _byPrompt = works
        .Where(work => work.Entry.Prompt is not null && work.Files.Count > 0 && work.Files.Count == work.Entry.Pictures.Count)
        .ToLookup(work => work.Entry.Prompt!, StringComparer.Ordinal);

    /// <summary>The pictures drawn under this name with the same parameters; null when there are none or one of them is gone.</summary>
    /// <param name="name">The name of the drawing in its batch.</param>
    /// <param name="wanted">How it is asked for.</param>
    public BatchedDrawing? Find(string name, DrawingParameters wanted)
    {
        PastWork? done = _byPrompt[wanted.Prompt]
            .Where(work => IsSame(work, wanted) && !IsOfAnother(work, wanted.File) && work.Files.All(file => IsStillThere(file, wanted.File)))
            .MaxBy(work => work.Files[0].Path == wanted.File);

        if (done is null)
            return null;

        IEnumerable<SavedPicture> pictures = done.Files.Zip(done.Entry.Pictures, (file, picture) => new SavedPicture(file.Path, picture.Seed, picture.Width, picture.Height));

        return new BatchedDrawing(name, [.. pictures], IsSkipped: true);
    }

    private static bool IsSame(PastWork work, DrawingParameters wanted)
    {
        IReadOnlyList<DrawnPicture> pictures = work.Entry.Pictures;
        bool isCounted = wanted.Seeds.Count > 0 ? pictures.Select(picture => picture.Seed).SequenceEqual(wanted.Seeds) : pictures.Count == wanted.Count;
        bool isSized = pictures.All(picture => picture.Width == wanted.Width && picture.Height == wanted.Height);
        bool isOfModel = string.IsNullOrWhiteSpace(wanted.Model) || work.Entry.Model == wanted.Model;

        return isCounted && isSized && isOfModel && (wanted.Steps is null || work.Entry.Steps == wanted.Steps);
    }

    /// <remarks>lemon-2.png is the second file of lemon, unless the batch has a drawing of that name too.</remarks>
    private bool IsOfAnother(PastWork work, string wanted) => work.Files[0].Path != wanted && _wanted.Contains(work.Files[0].Path);

    private bool IsStillThere(WorkFile file, string wanted) => PictureFile.IsNamedAfter(file.Path, wanted) && files.VersionOf(file.Path) is not null;
}
